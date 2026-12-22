namespace Platform.IntegrationTests.Accounts;

using System.Net;
using System.Text.Json;
using App.Api.Accounts;
using Platform.Domain.Access;
using Platform.Domain.Tenancy;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Xunit;

/// <summary>
/// Permissão antes de
/// qualquer leitura da conta, CSRF, instalação inativa, limite de taxa somando as rotas de contas, log e
/// histórico sem dado pessoal nem segredo.
/// </summary>
public sealed class TestesSegurancaContas(FixtureInstalacaoPostgres fixture)
    : TesteContasBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    /// <summary>As 11 operações de contas e a lista de perfis (método, rota relativa à conta, corpo).</summary>
    public static TheoryData<string, string, string?> Operacoes() => new()
    {
        { "GET", "{lista}", null },
        { "POST", "{lista}", """{"displayName":"Nova","email":"nova@exemplo.test","profile":"usuario","password":"Provisoria#2026a"}""" },
        { "GET", "", null },
        { "PATCH", "", """{"displayName":"Outro"}""" },
        { "POST", "/change-profile", """{"profile":"administrador"}""" },
        { "POST", "/block", """{"reason":"leave"}""" },
        { "POST", "/unblock", null },
        { "POST", "/deactivate", """{"reason":"leave"}""" },
        { "POST", "/reactivate", """{"password":"Redefinida#2026b"}""" },
        { "POST", "/reset-password", """{"password":"Redefinida#2026b"}""" },
        { "POST", "/end-sessions", null },
        { "GET", "{perfis}", null },
    };

    [Theory]
    [MemberData(nameof(Operacoes))]
    public async Task SemPermissaoDeLer_403IdenticoComIdExistenteOuInexistente(string metodo, string rota, string? corpo)
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid idUsuario, ClienteAcessoHttp usuario) = await EntrarComPerfilAsync(api, CodigosPerfil.Usuario);
        Guid existente = await CriarAlvoAsync(primeiroAcessoConcluido: false);
        Guid inexistente = Guid.CreateVersion7();
        Relogio.Avancar(TimeSpan.FromMinutes(2));
        DateTimeOffset ultimoUso = (await ContasSinteticas.SessoesAsync(A, idUsuario)).Single().UltimoUsoEm;

        // Act
        using HttpResponseMessage comExistente = await usuario.EnviarAsync(new HttpMethod(metodo), Rota(rota, existente), corpo);
        using HttpResponseMessage comInexistente = await usuario.EnviarAsync(new HttpMethod(metodo), Rota(rota, inexistente), corpo);

        // Assert
        JsonElement a = await AssegurarProblemaAsync(comExistente, HttpStatusCode.Forbidden, "TENANT_ACCESS_DENIED");
        JsonElement b = await AssegurarProblemaAsync(comInexistente, HttpStatusCode.Forbidden, "TENANT_ACCESS_DENIED");
        Assert.Equal(SemTraceId(a), SemTraceId(b));
        Assert.Empty(await RegistrosAsync(existente));
        Assert.Equal(ultimoUso, (await ContasSinteticas.SessoesAsync(A, idUsuario)).Single().UltimoUsoEm);
    }

    [Theory]
    [MemberData(nameof(Operacoes))]
    public async Task SoLeitura_Mutacoes403LeiturasPassam(string metodo, string rota, string? corpo)
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A, ComPerfilGestor());
        (_, ClienteAcessoHttp auditor) = await EntrarComPerfilAsync(api, PerfilAuditor);
        Guid alvo = await CriarAlvoAsync(primeiroAcessoConcluido: false);

        // Act
        using HttpResponseMessage resposta = await auditor.EnviarAsync(new HttpMethod(metodo), Rota(rota, alvo), corpo);

        // Assert
        if (metodo == "GET")
        {
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        }
        else
        {
            await AssegurarProblemaAsync(resposta, HttpStatusCode.Forbidden, "TENANT_ACCESS_DENIED");
            Assert.Empty(await RegistrosAsync(alvo));
        }
    }

    [Theory]
    [MemberData(nameof(Operacoes))]
    public async Task MutacaoSemCsrf_400SemEfeitoNemRegistro(string metodo, string rota, string? corpo)
    {
        // Arrange
        Assert.SkipWhen(metodo == "GET", "Leituras não exigem CSRF.");
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync(primeiroAcessoConcluido: false);
        cliente.TokenCsrf = null;

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(new HttpMethod(metodo), Rota(rota, alvo), corpo);

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.BadRequest, "CSRF_INVALID");
        Assert.Empty(await RegistrosAsync(alvo));
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, alvo);
        Assert.Equal(CodigosPerfil.Usuario, conta.CodigoPerfil);
        Assert.True(conta.EstaAtivo);
        Assert.Null(conta.BloqueadaEm);
    }

    [Theory]
    [MemberData(nameof(Operacoes))]
    public async Task InstalacaoInativa_409TenantUnavailable(string metodo, string rota, string? corpo)
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync(primeiroAcessoConcluido: false);
        FabricaApiInstalacao inativa = CriarApi(A, new OpcoesFabricaApi { Estado = EstadoTenant.Inativo, DiretorioChaves = api.DiretorioChaves });
        ClienteAcessoHttp clienteInativa = CriarCliente(inativa);
        foreach ((string nome, string valor) in cliente.Cookies)
        {
            clienteInativa.Cookies[nome] = valor;
        }

        await clienteInativa.ObterTokenAsync();

        // Act
        using HttpResponseMessage resposta = await clienteInativa.EnviarAsync(new HttpMethod(metodo), Rota(rota, alvo), corpo);

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.Conflict, "TENANT_UNAVAILABLE");
        Assert.Empty(await RegistrosAsync(alvo));
    }

    [Theory]
    [MemberData(nameof(Operacoes))]
    public async Task SemSessao_401AuthRequired(string metodo, string rota, string? corpo)
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        ClienteAcessoHttp anonimo = CriarCliente(api);
        await anonimo.ObterTokenAsync();

        // Act
        using HttpResponseMessage resposta = await anonimo.EnviarAsync(new HttpMethod(metodo), Rota(rota, Guid.CreateVersion7()), corpo);

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
    }

    [Fact]
    public async Task LimiteDeTaxa_DecimaPrimeiraMutacaoSomandoAsRotas_429SemRenovarSessao()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A, new OpcoesFabricaApi { LimiteContas = new OpcoesLimiteContas() });
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        List<Guid> alvos = [];
        for (int i = 0; i < 6; i++)
        {
            alvos.Add(await CriarAlvoAsync());
        }

        Guid extra = await CriarAlvoAsync();
        Relogio.Avancar(TimeSpan.FromSeconds(1));

        // Act: 10 mutações em rotas diferentes de contas (5 bloqueios e 5 desbloqueios) e a 11ª.
        List<HttpStatusCode> aceitas = [];
        foreach (Guid alvo in alvos.Take(5))
        {
            using HttpResponseMessage bloqueio = await ComandoAsync(cliente, alvo, "block", """{"reason":"leave"}""");
            using HttpResponseMessage desbloqueio = await ComandoAsync(cliente, alvo, "unblock");
            aceitas.Add(bloqueio.StatusCode);
            aceitas.Add(desbloqueio.StatusCode);
        }

        DateTimeOffset ultimoUso = (await ContasSinteticas.SessoesAsync(A, autor)).Single().UltimoUsoEm;
        Relogio.Avancar(TimeSpan.FromMinutes(2) - TimeSpan.FromSeconds(1));
        using HttpResponseMessage excedente = await ComandoAsync(cliente, extra, "block", """{"reason":"leave"}""");

        // Assert
        Assert.All(aceitas, s => Assert.Equal(HttpStatusCode.OK, s));
        await AssegurarProblemaAsync(excedente, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
        Assert.True(excedente.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Null((await ContasSinteticas.ContaAsync(A, extra)).BloqueadaEm);
        Assert.Equal(ultimoUso, (await ContasSinteticas.SessoesAsync(A, autor)).Single().UltimoUsoEm);
    }

    [Fact]
    public async Task Logs_SemDadoPessoalComRotaCodigoOperacaoETraceId()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        const string NomeSintetico = "Nome Rastreavel Sintetico";
        string emailSintetico = ContasSinteticas.NovoEmail("rastreavel");
        string emailCriado = ContasSinteticas.NovoEmail("criada-rastreavel");
        Guid alvo = await CriarAlvoAsync(email: emailSintetico, nome: NomeSintetico, primeiroAcessoConcluido: false);

        // Act: sucesso e recusa em rotas de contas.
        using HttpResponseMessage lista = await cliente.EnviarAsync(HttpMethod.Get, $"{RotaContas}?search=Rastreavel");
        using HttpResponseMessage criacao = await cliente.EnviarAsync(
            HttpMethod.Post,
            RotaContas,
            JsonSerializer.Serialize(new { displayName = NomeSintetico, email = emailCriado, profile = "usuario", password = SenhaProvisoria }));
        using HttpResponseMessage duplicada = await cliente.EnviarAsync(
            HttpMethod.Post,
            RotaContas,
            JsonSerializer.Serialize(new { displayName = NomeSintetico, email = emailCriado, profile = "usuario", password = SenhaProvisoria }));
        using HttpResponseMessage correcao = await cliente.EnviarAsync(
            HttpMethod.Patch, RotaConta(alvo), JsonSerializer.Serialize(new { email = ContasSinteticas.NovoEmail("corrigida-rastreavel") }));
        using HttpResponseMessage redefinicao = await ComandoAsync(cliente, alvo, "reset-password", JsonSerializer.Serialize(new { password = OutraSenha }));

        // Assert
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicada.StatusCode);
        Assert.Equal(HttpStatusCode.OK, correcao.StatusCode);
        Assert.Equal(HttpStatusCode.OK, redefinicao.StatusCode);
        string logs = string.Join('\n', api.Logs.Entradas.Select(e => e.TextoCompleto));
        Assert.DoesNotContain(NomeSintetico, logs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("rastreavel", logs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(SenhaProvisoria, logs, StringComparison.Ordinal);
        Assert.DoesNotContain(OutraSenha, logs, StringComparison.Ordinal);
        foreach (string cookie in cliente.Cookies.Values)
        {
            Assert.DoesNotContain(cookie, logs, StringComparison.Ordinal);
        }

        // Sucesso e recusa: rota, código, IdOperacao e traceId (evento das rotas de contas).
        EntradaLog[] contas = [.. api.Logs.Entradas.Where(e => e.Categoria == "App.Api.Accounts.EndpointsContas")];
        Assert.Contains(contas, e => e.Estado.Contains("Codigo=CONTA_EMAIL_JA_CADASTRADO", StringComparison.Ordinal));
        Assert.Contains(contas, e => e.Estado.Contains("Codigo=SUCESSO", StringComparison.Ordinal));
        Assert.All(contas, e =>
        {
            Assert.Contains("Rota=", e.Estado, StringComparison.Ordinal);
            Assert.Matches("TraceId=[0-9a-f]{32}", e.Estado);
            Assert.Matches("IdOperacao=[0-9a-f-]{36}", e.Estado);
        });
    }

    [Fact]
    public async Task Historico_SemSenhaHashTicketOuSessao()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync(primeiroAcessoConcluido: false);
        string hashAntes = (await ContasSinteticas.ContaAsync(A, alvo)).PasswordHash!;

        // Act
        using HttpResponseMessage redefinicao = await ComandoAsync(cliente, alvo, "reset-password", JsonSerializer.Serialize(new { password = OutraSenha }));
        using HttpResponseMessage reativacao = await ComandoAsync(cliente, alvo, "deactivate", """{"reason":"other"}""");

        // Assert
        Assert.Equal(HttpStatusCode.OK, redefinicao.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reativacao.StatusCode);
        string hashDepois = (await ContasSinteticas.ContaAsync(A, alvo)).PasswordHash!;
        string historico = JsonSerializer.Serialize(await RegistrosAsync(alvo));
        Assert.DoesNotContain(OutraSenha, historico, StringComparison.Ordinal);
        Assert.DoesNotContain(hashAntes, historico, StringComparison.Ordinal);
        Assert.DoesNotContain(hashDepois, historico, StringComparison.Ordinal);
        foreach (string cookie in cliente.Cookies.Values)
        {
            Assert.DoesNotContain(cookie, historico, StringComparison.Ordinal);
        }
    }

    private static string Rota(string rota, Guid id) => rota switch
    {
        "{lista}" => RotaContas,
        "{perfis}" => "/api/v1/profiles",
        _ => RotaConta(id) + rota,
    };

    private static string SemTraceId(JsonElement problema) =>
        JsonSerializer.Serialize(problema.EnumerateObject()
            .Where(p => p.Name is not "traceId" and not "instance")
            .ToDictionary(p => p.Name, p => p.Value.ToString()));
}

namespace Platform.IntegrationTests.Http;

using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Platform.Domain.Access;
using Platform.Domain.Tenancy;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Platform.IntegrationTests.Support;
using Xunit;

/// <summary>
/// <c>PUT /api/v1/me/password</c>.
/// </summary>
public sealed class TestesTrocaPropriaSenha(FixtureInstalacaoPostgres fixture)
    : TesteHttpBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    private const string RotaSenha = "/api/v1/me/password";
    private const string NovaSenha = "NovaSenhaDefinitiva#9";
    private const string SenhaErrada = "SenhaErrada#2026x";

    [Fact]
    public async Task Sucesso_SubstituiASessaoRevogaAsOutrasTornaDefinitivaERegistraSemSenha()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        string nome = "Pessoa Troca " + Guid.NewGuid().ToString("N")[..6];
        (Guid id, string email) = await CriarContaAsync(nome, provisoria: true);
        ClienteAcessoHttp outra = CriarCliente(api);
        await outra.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        string cookieAntigo = cliente.Cookies["bps-session"];
        Guid idSessaoAntiga = (await api.SessaoCorrenteAsync(id)).IdSessao;
        string hashAnterior = (await ContasSinteticas.ContaAsync(A, id)).PasswordHash!;

        // Act
        using HttpResponseMessage troca = await TrocarAsync(cliente, ContasSinteticas.SenhaPadraoA, NovaSenha);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, troca.StatusCode);
        Assert.True(troca.Headers.CacheControl?.NoStore);
        Assert.Contains(cliente.UltimoSetCookie, c => c.StartsWith("bps-session=", StringComparison.Ordinal));
        Assert.NotEqual(cookieAntigo, cliente.Cookies["bps-session"]);

        using (HttpResponseMessage meNovo = await cliente.MeAsync())
        {
            Assert.Equal("definitive", (await AssegurarSucessoAsync(meNovo)).GetProperty("passwordStatus").GetString());
        }

        ClienteAcessoHttp antigo = CriarCliente(api);
        antigo.Cookies["bps-session"] = cookieAntigo;
        using (HttpResponseMessage meAntigo = await antigo.MeAsync())
        {
            await AssegurarProblemaAsync(meAntigo, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
        }

        using (HttpResponseMessage meOutra = await outra.MeAsync())
        {
            await AssegurarProblemaAsync(meOutra, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
        }

        List<SessaoAutenticacao> sessoes = await ContasSinteticas.SessoesAsync(A, id);
        Assert.Equal(3, sessoes.Count);
        Assert.Single(sessoes, s => s.RevogadaEm is null);
        Assert.NotNull(sessoes.Single(s => s.IdSessao == idSessaoAntiga).RevogadaEm);

        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, id);
        Assert.Null(conta.SenhaProvisoriaAte);
        Assert.True(conta.PrimeiroAcessoConcluido);
        using (HttpResponseMessage login = await CriarCliente(api).LoginAsync(email, NovaSenha))
        {
            Assert.Equal(HttpStatusCode.Created, login.StatusCode);
        }

        RegistroOperacaoAcesso registro = Assert.Single(await RegistrosAsync(id));
        Assert.Equal(TipoOperacaoAcesso.TrocarPropriaSenha, registro.TipoOperacao);
        Assert.Equal(PapelExecutorOperacao.Usuario, registro.PapelExecutor);
        Assert.Equal(id, registro.IdUsuarioAutor);
        Assert.Equal(id, registro.IdUsuarioAlvo);
        Assert.Null(registro.LoginOperador);
        Assert.Equal(ResultadoOperacaoAcesso.Sucesso, registro.Resultado);
        string linha = await LinhaRegistroAsync(registro.IdOperacao);
        foreach (string segredo in new[] { NovaSenha, ContasSinteticas.SenhaPadraoA, hashAnterior, conta.PasswordHash!, email, nome })
        {
            Assert.DoesNotContain(segredo, linha, StringComparison.Ordinal);
        }

        AssegurarLogsSemDados(api, email, nome, idSessaoAntiga);
    }

    [Fact]
    public async Task SenhaAtualErrada_422EContaFalha_QuintaFalhaBloqueiaERevogaTodas()
    {
        // Arrange: limite de taxa folgado para chegar à quinta falha.
        FabricaApiInstalacao api = CriarApi(A, new OpcoesFabricaApi { LimiteContas = new App.Api.Accounts.OpcoesLimiteContas { TrocasSenhaPorJanela = 100 } });
        (Guid id, string email) = await CriarContaAsync();
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);

        // Act + Assert: quatro falhas contadas, sessão preservada.
        for (int tentativa = 1; tentativa <= 4; tentativa++)
        {
            using HttpResponseMessage errada = await TrocarAsync(cliente, SenhaErrada, NovaSenha);
            await AssegurarProblemaAsync(errada, (HttpStatusCode)422, "CONTA_SENHA_ATUAL_INCORRETA");
            Assert.Equal(tentativa, (await ContasSinteticas.ContaAsync(A, id)).AccessFailedCount);
        }

        using (HttpResponseMessage me = await cliente.MeAsync())
        {
            await AssegurarSucessoAsync(me);
        }

        using (HttpResponseMessage quinta = await TrocarAsync(cliente, SenhaErrada, NovaSenha))
        {
            await AssegurarProblemaAsync(quinta, (HttpStatusCode)422, "CONTA_SENHA_ATUAL_INCORRETA");
        }

        using (HttpResponseMessage depois = await cliente.MeAsync())
        {
            await AssegurarProblemaAsync(depois, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
        }

        Assert.All(await ContasSinteticas.SessoesAsync(A, id), s => Assert.NotNull(s.RevogadaEm));
        Assert.NotNull((await ContasSinteticas.ContaAsync(A, id)).LockoutEnd);
        Assert.Empty(await RegistrosAsync(id));
    }

    [Fact]
    public async Task NovaIgualAAtual_422SemGravar()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, string email) = await CriarContaAsync();
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        string carimbo = (await ContasSinteticas.ContaAsync(A, id)).SecurityStamp!;

        // Act
        using HttpResponseMessage resposta = await TrocarAsync(cliente, ContasSinteticas.SenhaPadraoA, ContasSinteticas.SenhaPadraoA);

        // Assert
        await AssegurarProblemaAsync(resposta, (HttpStatusCode)422, "CONTA_SENHA_IGUAL_ATUAL");
        Assert.Equal(carimbo, (await ContasSinteticas.ContaAsync(A, id)).SecurityStamp);
        Assert.Empty(await RegistrosAsync(id));
    }

    [Fact]
    public async Task NovaForaDaPolitica_400PorCampoSemEcoar()
    {
        // Arrange
        const string Fraca = "fraquinha-sem-regra";
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, string email) = await CriarContaAsync();
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);

        // Act
        using HttpResponseMessage resposta = await TrocarAsync(cliente, ContasSinteticas.SenhaPadraoA, Fraca);

        // Assert
        JsonElement problema = await AssegurarProblemaAsync(resposta, HttpStatusCode.BadRequest, "INPUT_INVALID");
        Assert.True(problema.GetProperty("errors").TryGetProperty("newPassword", out _));
        Assert.DoesNotContain(Fraca, problema.GetRawText(), StringComparison.Ordinal);
        Assert.Equal(0, (await ContasSinteticas.ContaAsync(A, id)).AccessFailedCount);
    }

    [Fact]
    public async Task SemCsrf_400SemEfeitoNemRegistro()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, string email) = await CriarContaAsync();
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        string hash = (await ContasSinteticas.ContaAsync(A, id)).PasswordHash!;
        cliente.TokenCsrf = null;

        // Act
        using HttpResponseMessage resposta = await TrocarAsync(cliente, ContasSinteticas.SenhaPadraoA, NovaSenha);

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.BadRequest, "CSRF_INVALID");
        Assert.Equal(hash, (await ContasSinteticas.ContaAsync(A, id)).PasswordHash);
        Assert.Empty(await RegistrosAsync(id));
    }

    [Fact]
    public async Task QuartaTrocaNoMinuto_429ComRetryAfterSemRenovarASessao()
    {
        // Arrange: três tentativas consomem a janela (o limite conta antes da senha).
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, string email) = await CriarContaAsync();
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        for (int i = 0; i < 3; i++)
        {
            using HttpResponseMessage errada = await TrocarAsync(cliente, SenhaErrada, NovaSenha);
            Assert.Equal((HttpStatusCode)422, errada.StatusCode);
        }

        SessaoAutenticacao antes = await api.SessaoCorrenteAsync(id);
        Relogio.Avancar(TimeSpan.FromSeconds(30));

        // Act
        using HttpResponseMessage limitada = await TrocarAsync(cliente, ContasSinteticas.SenhaPadraoA, NovaSenha);

        // Assert
        await AssegurarProblemaAsync(limitada, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
        Assert.Matches("^[0-9]+$", Assert.Single(limitada.Headers.GetValues("Retry-After")));
        SessaoAutenticacao depois = await api.SessaoCorrenteAsync(id);
        Assert.Equal(antes.UltimoUsoEm, depois.UltimoUsoEm);
        Assert.Equal(antes.Versao, depois.Versao);
        Assert.Equal(3, (await ContasSinteticas.ContaAsync(A, id)).AccessFailedCount);
    }

    [Fact]
    public async Task StatusDeclarados_SemSessao401_InstalacaoInativa409_FalhaDePersistencia503()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, string email) = await CriarContaAsync();
        ClienteAcessoHttp anonimo = CriarCliente(api);
        await anonimo.ObterTokenAsync();
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        FabricaApiInstalacao inativa = CriarApi(A, new OpcoesFabricaApi { Estado = EstadoTenant.Inativo, DiretorioChaves = api.DiretorioChaves });
        ClienteAcessoHttp clienteInativa = CriarCliente(inativa);
        foreach ((string nomeCookie, string valor) in cliente.Cookies)
        {
            clienteInativa.Cookies[nomeCookie] = valor;
        }

        await clienteInativa.ObterTokenAsync();

        // Act
        using HttpResponseMessage semSessao = await TrocarAsync(anonimo, ContasSinteticas.SenhaPadraoA, NovaSenha);
        using HttpResponseMessage instalacaoInativa = await TrocarAsync(clienteInativa, ContasSinteticas.SenhaPadraoA, NovaSenha);
        api.Falhas.FalharProximosCommits(1);
        using HttpResponseMessage falha = await TrocarAsync(cliente, ContasSinteticas.SenhaPadraoA, NovaSenha);

        // Assert
        await AssegurarProblemaAsync(semSessao, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
        await AssegurarProblemaAsync(instalacaoInativa, HttpStatusCode.Conflict, "TENANT_UNAVAILABLE");
        await AssegurarProblemaAsync(falha, HttpStatusCode.ServiceUnavailable, "DEPENDENCY_UNAVAILABLE");
        Assert.DoesNotContain(cliente.UltimoSetCookie, c => c.StartsWith("bps-session=", StringComparison.Ordinal));
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, id);
        Assert.NotNull(conta.PasswordHash);
        Assert.Empty(await RegistrosAsync(id));
        using HttpResponseMessage login = await CriarCliente(api).LoginAsync(email, ContasSinteticas.SenhaPadraoA);
        Assert.Equal(HttpStatusCode.Created, login.StatusCode);
    }

    private static Task<HttpResponseMessage> TrocarAsync(ClienteAcessoHttp cliente, string atual, string nova) =>
        cliente.EnviarAsync(HttpMethod.Put, RotaSenha, JsonSerializer.Serialize(new { currentPassword = atual, newPassword = nova }));

    private static void AssegurarLogsSemDados(FabricaApiInstalacao api, string email, string nome, Guid idSessao)
    {
        foreach (EntradaLog entrada in api.Logs.Entradas)
        {
            string texto = entrada.Mensagem + entrada.Estado + entrada.Excecao;
            Assert.DoesNotContain(email, texto, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(nome, texto, StringComparison.Ordinal);
            Assert.DoesNotContain(NovaSenha, texto, StringComparison.Ordinal);
            Assert.DoesNotContain(ContasSinteticas.SenhaPadraoA, texto, StringComparison.Ordinal);
            Assert.DoesNotContain(idSessao.ToString(), texto, StringComparison.OrdinalIgnoreCase);
        }
    }

    private async Task<(Guid Id, string Email)> CriarContaAsync(string nome = "Pessoa Sintética", bool provisoria = false)
    {
        string email = ContasSinteticas.NovoEmail("troca");
        Guid id = await ContasSinteticas.CriarContaAsync(A, Relogio, email, ContasSinteticas.SenhaPadraoA, nome: nome);
        if (provisoria)
        {
            await ContasSinteticas.AlterarContaAsync(A, Relogio, id, u =>
            {
                u.SenhaProvisoriaAte = Relogio.GetUtcNow().AddDays(7);
                u.PrimeiroAcessoConcluido = false;
            });
        }

        return (id, email);
    }

    private async Task<List<RegistroOperacaoAcesso>> RegistrosAsync(Guid idUsuario)
    {
        await using AcessoTenantDbContext owner = BancoTeste.CriarContexto(A.StringConexaoProprietario);
        return await owner.OperacoesAcesso.AsNoTracking()
            .Where(r => r.IdUsuarioAlvo == idUsuario)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string> LinhaRegistroAsync(Guid idOperacao)
    {
        await using NpgsqlConnection conexao = new(A.StringConexaoProprietario);
        await conexao.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlCommand comando = new("SELECT t::text FROM access.operacoes_acesso t WHERE \"IdOperacao\" = @id", conexao);
        comando.Parameters.AddWithValue("id", idOperacao);
        return (string)(await comando.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}

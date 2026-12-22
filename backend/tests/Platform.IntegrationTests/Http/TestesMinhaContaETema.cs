namespace Platform.IntegrationTests.Http;

using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Platform.Domain.Access;
using Platform.Domain.Tenancy;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Platform.IntegrationTests.Support;
using Xunit;

/// <summary>
/// Própria conta, tema e lista de perfis.
/// </summary>
public sealed class TestesMinhaContaETema(FixtureInstalacaoPostgres fixture)
    : TesteHttpBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    private const string RotaTema = "/api/v1/me/theme";
    private const string RotaPerfis = "/api/v1/profiles";
    private const int EventoPerfilDesconhecido = 1004;

    [Fact]
    public async Task Me_DevolvePerfilTemaESituacaoDaSenha()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, string email, ClienteAcessoHttp cliente) = await EntrarAsync(api);

        // Act
        using HttpResponseMessage resposta = await cliente.MeAsync();

        // Assert
        JsonElement me = await AssegurarSucessoAsync(resposta);
        Assert.Equal(email, me.GetProperty("email").GetString());
        Assert.Equal(CodigosPerfil.Usuario, me.GetProperty("profile").GetProperty("code").GetString());
        Assert.Equal(NomePerfil(CodigosPerfil.Usuario), me.GetProperty("profile").GetProperty("name").GetString());
        Assert.Equal("system", me.GetProperty("themePreference").GetString());
        Assert.Equal("definitive", me.GetProperty("passwordStatus").GetString());
    }

    [Fact]
    public async Task CorrigirProprioNome_200ComCurrentUserERegistroComAnteriorENovo()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, _, ClienteAcessoHttp cliente) = await EntrarAsync(api, nome: "Nome Antigo");

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Patch, ClienteAcessoHttp.RotaMe, """{"displayName":"  Nome Novo  "}""");

        // Assert
        JsonElement me = await AssegurarSucessoAsync(resposta);
        Assert.Equal("Nome Novo", me.GetProperty("displayName").GetString());
        Assert.Equal("Nome Novo", (await ContasSinteticas.ContaAsync(A, id)).NomeExibicao);
        RegistroOperacaoAcesso registro = Assert.Single(await RegistrosAsync(id));
        Assert.Equal(TipoOperacaoAcesso.CorrigirProprioNome, registro.TipoOperacao);
        Assert.Equal(PapelExecutorOperacao.Usuario, registro.PapelExecutor);
        Assert.Equal(id, registro.IdUsuarioAutor);
        Assert.Equal("Nome Antigo", registro.NomeAnterior);
        Assert.Equal("Nome Novo", registro.NomeNovo);
        Assert.Null(registro.EmailAnterior);
        Assert.Null(registro.EmailNovo);
    }

    [Fact]
    public async Task CorrigirProprioNome_ComEmailNoCorpo_400SemGravar()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, string email, ClienteAcessoHttp cliente) = await EntrarAsync(api);

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(
            HttpMethod.Patch, ClienteAcessoHttp.RotaMe, """{"displayName":"Outro","email":"outro@teste.local"}""");

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.BadRequest, "INPUT_INVALID");
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, id);
        Assert.Equal(email, conta.Email);
        Assert.Equal("Pessoa Sintética", conta.NomeExibicao);
        Assert.Empty(await RegistrosAsync(id));
    }

    [Fact]
    public async Task Tema_204PersistidoDevolvidoNoMeSemRegistro()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, _, ClienteAcessoHttp cliente) = await EntrarAsync(api);

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Put, RotaTema, """{"theme":"dark"}""");
        using HttpResponseMessage repetida = await cliente.EnviarAsync(HttpMethod.Put, RotaTema, """{"theme":"dark"}""");
        using HttpResponseMessage me = await cliente.MeAsync();

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        Assert.True(resposta.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.NoContent, repetida.StatusCode);
        Assert.Equal(PreferenciaTema.Escuro, (await ContasSinteticas.ContaAsync(A, id)).PreferenciaTema);
        Assert.Equal("dark", (await AssegurarSucessoAsync(me)).GetProperty("themePreference").GetString());
        Assert.Empty(await RegistrosAsync(id));
    }

    [Fact]
    public async Task Tema_ForaDoContrato_400PorCampo()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, _, ClienteAcessoHttp cliente) = await EntrarAsync(api);

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Put, RotaTema, """{"theme":"escuro"}""");

        // Assert
        JsonElement problema = await AssegurarProblemaAsync(resposta, HttpStatusCode.BadRequest, "INPUT_INVALID");
        Assert.True(problema.GetProperty("errors").TryGetProperty("theme", out _));
    }

    [Fact]
    public async Task Mutacoes_SemCsrf_400SemEfeito()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, _, ClienteAcessoHttp cliente) = await EntrarAsync(api);
        cliente.TokenCsrf = null;

        // Act
        using HttpResponseMessage nome = await cliente.EnviarAsync(HttpMethod.Patch, ClienteAcessoHttp.RotaMe, """{"displayName":"Sem Token"}""");
        using HttpResponseMessage tema = await cliente.EnviarAsync(HttpMethod.Put, RotaTema, """{"theme":"light"}""");

        // Assert
        await AssegurarProblemaAsync(nome, HttpStatusCode.BadRequest, "CSRF_INVALID");
        await AssegurarProblemaAsync(tema, HttpStatusCode.BadRequest, "CSRF_INVALID");
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, id);
        Assert.Equal("Pessoa Sintética", conta.NomeExibicao);
        Assert.Equal(PreferenciaTema.Sistema, conta.PreferenciaTema);
    }

    [Fact]
    public async Task Perfis_Administrador_200NaOrdemComPermissoesENomes()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, _, ClienteAcessoHttp cliente) = await EntrarAsync(api);
        await ContasSinteticas.DefinirPerfilAsync(A, Relogio, id, CodigosPerfil.Administrador);

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Get, RotaPerfis);

        // Assert
        JsonElement corpo = await AssegurarSucessoAsync(resposta);
        JsonElement[] itens = [.. corpo.GetProperty("items").EnumerateArray()];
        Assert.Equal(
            CodigosPerfil.Definicoes.Select(d => d.Codigo),
            itens.Select(i => i.GetProperty("code").GetString()));
        Assert.All(itens, i => Assert.True(i.GetProperty("assignable").GetBoolean()));
        JsonElement administrador = itens.Single(i => i.GetProperty("code").GetString() == CodigosPerfil.Administrador);
        Assert.Equal(NomePerfil(CodigosPerfil.Administrador), administrador.GetProperty("name").GetString());
        string[] permissoesAdministrador = [.. administrador.GetProperty("permissions").EnumerateArray().Select(p => p.GetProperty("code").GetString()!)];
        Assert.Equal(CodigosPermissao.Definicoes.Select(d => d.Codigo).Order(StringComparer.Ordinal), permissoesAdministrador);
        JsonElement usuario = itens.Single(i => i.GetProperty("code").GetString() == CodigosPerfil.Usuario);
        Assert.Equal(
            [CodigosPermissao.FundacaoContextoLer],
            usuario.GetProperty("permissions").EnumerateArray().Select(p => p.GetProperty("code").GetString()));
        Assert.All(
            administrador.GetProperty("permissions").EnumerateArray(),
            p => Assert.False(string.IsNullOrEmpty(p.GetProperty("description").GetString())));
    }

    [Fact]
    public async Task Perfis_SemPermissaoDeLerContas_403SemDado()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, _, ClienteAcessoHttp cliente) = await EntrarAsync(api);

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Get, RotaPerfis);

        // Assert
        JsonElement problema = await AssegurarProblemaAsync(resposta, HttpStatusCode.Forbidden, "TENANT_ACCESS_DENIED");
        Assert.False(problema.TryGetProperty("items", out _));
    }

    [Fact]
    public async Task PerfilForaDoCatalogo_PermissoesVazias403EAvisoSemDadoPessoal()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        string nome = "Pessoa Perfil " + Guid.NewGuid().ToString("N")[..6];
        (Guid id, string email, ClienteAcessoHttp cliente) = await EntrarAsync(api, nome: nome);
        await ContasSinteticas.DefinirPerfilAsync(A, Relogio, id, "perfil-removido");

        // Act
        using HttpResponseMessage contexto = await cliente.ContextoAsync();
        using HttpResponseMessage me = await cliente.MeAsync();

        // Assert
        await AssegurarProblemaAsync(contexto, HttpStatusCode.Forbidden, "TENANT_ACCESS_DENIED");
        JsonElement perfil = (await AssegurarSucessoAsync(me)).GetProperty("profile");
        Assert.Equal("perfil-removido", perfil.GetProperty("code").GetString());
        // Um aviso por leitura da conta (contexto e identidade), só com o código do perfil.
        EntradaLog[] avisos = [.. api.Logs.Entradas.Where(e => e.Evento.Id == EventoPerfilDesconhecido)];
        Assert.Equal(2, avisos.Length);
        Assert.All(avisos, aviso =>
        {
            Assert.Equal(LogLevel.Warning, aviso.Nivel);
            string texto = aviso.Mensagem + aviso.Estado;
            Assert.Contains("perfil-removido", texto, StringComparison.Ordinal);
            Assert.DoesNotContain(email, texto, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(nome, texto, StringComparison.Ordinal);
            Assert.DoesNotContain(id.ToString(), texto, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Theory]
    [InlineData("GET", "/api/v1/me", null)]
    [InlineData("PATCH", "/api/v1/me", """{"displayName":"Status"}""")]
    [InlineData("PUT", RotaTema, """{"theme":"light"}""")]
    [InlineData("GET", RotaPerfis, null)]
    public async Task StatusDeclarados_401Sem_Sessao_409InstalacaoInativa_503FalhaDePersistencia(string metodo, string rota, string? corpo)
    {
        // Arrange
        HttpMethod verbo = new(metodo);
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, _, ClienteAcessoHttp cliente) = await EntrarAsync(api);
        await ContasSinteticas.DefinirPerfilAsync(A, Relogio, id, CodigosPerfil.Administrador);
        ClienteAcessoHttp anonimo = CriarCliente(api);
        await anonimo.ObterTokenAsync();
        FabricaApiInstalacao inativa = CriarApi(A, new OpcoesFabricaApi { Estado = EstadoTenant.Inativo, DiretorioChaves = api.DiretorioChaves });
        ClienteAcessoHttp clienteInativa = CriarCliente(inativa);
        foreach ((string nomeCookie, string valor) in cliente.Cookies)
        {
            clienteInativa.Cookies[nomeCookie] = valor;
        }

        await clienteInativa.ObterTokenAsync();

        // Act
        using HttpResponseMessage semSessao = await anonimo.EnviarAsync(verbo, rota, corpo);
        using HttpResponseMessage instalacaoInativa = await clienteInativa.EnviarAsync(verbo, rota, corpo);
        Relogio.Avancar(TimeSpan.FromMinutes(2));
        api.Falhas.FalharProximosRegistrosUso(1);
        using HttpResponseMessage falha = await cliente.EnviarAsync(verbo, rota, corpo);

        // Assert
        await AssegurarProblemaAsync(semSessao, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
        await AssegurarProblemaAsync(instalacaoInativa, HttpStatusCode.Conflict, "TENANT_UNAVAILABLE");
        await AssegurarProblemaAsync(falha, HttpStatusCode.ServiceUnavailable, "DEPENDENCY_UNAVAILABLE");
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, id);
        Assert.Equal("Pessoa Sintética", conta.NomeExibicao);
        Assert.Equal(PreferenciaTema.Sistema, conta.PreferenciaTema);
    }

    private static string NomePerfil(string codigo) => CodigosPerfil.Definicoes.Single(d => d.Codigo == codigo).Nome;

    private async Task<(Guid Id, string Email, ClienteAcessoHttp Cliente)> EntrarAsync(FabricaApiInstalacao api, string nome = "Pessoa Sintética")
    {
        string email = ContasSinteticas.NovoEmail("minhaconta");
        Guid id = await ContasSinteticas.CriarContaAsync(A, Relogio, email, ContasSinteticas.SenhaPadraoA, nome: nome);
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        return (id, email, cliente);
    }

    private async Task<List<RegistroOperacaoAcesso>> RegistrosAsync(Guid idUsuario)
    {
        await using AcessoTenantDbContext owner = BancoTeste.CriarContexto(A.StringConexaoProprietario);
        return await owner.OperacoesAcesso.AsNoTracking()
            .Where(r => r.IdUsuarioAlvo == idUsuario)
            .ToListAsync(TestContext.Current.CancellationToken);
    }
}

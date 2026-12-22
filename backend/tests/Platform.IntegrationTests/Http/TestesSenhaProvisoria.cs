namespace Platform.IntegrationTests.Http;

using System.Net;
using System.Text.Json;
using Platform.Domain.Access;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Xunit;

/// <summary>
/// Senha provisória no login e na sessão (padrão negar com a lista
/// permitida), provisória vencida, bloqueio administrativo e último acesso.
/// </summary>
public sealed class TestesSenhaProvisoria(FixtureInstalacaoPostgres fixture)
    : TesteHttpBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    private const string RotaPerfis = "/api/v1/profiles";
    private const string RotaTema = "/api/v1/me/theme";
    private const string RotaSenha = "/api/v1/me/password";
    private const string NovaSenha = "NovaSenhaDefinitiva#9";

    [Fact]
    public async Task ProvisoriaVigente_CriaSessao_SoAListaPermitidaFunciona_DemaisRecusamSemRenovar()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, string email) = await CriarComProvisoriaAsync(Relogio.GetUtcNow().AddDays(7));
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        JsonElement me;
        using (HttpResponseMessage respostaMe = await cliente.MeAsync())
        {
            me = await AssegurarSucessoAsync(respostaMe);
        }

        SessaoAutenticacao antes = await api.SessaoCorrenteAsync(id);
        Relogio.Avancar(TimeSpan.FromMinutes(2));

        // Act
        List<HttpResponseMessage> recusadas =
        [
            await cliente.ContextoAsync(),
            await cliente.EnviarAsync(HttpMethod.Patch, ClienteAcessoHttp.RotaMe, """{"displayName":"Outro Nome"}"""),
            await cliente.EnviarAsync(HttpMethod.Put, RotaTema, """{"theme":"dark"}"""),
            await cliente.EnviarAsync(HttpMethod.Get, RotaPerfis),
        ];

        // Assert
        Assert.Equal("provisional", me.GetProperty("passwordStatus").GetString());
        foreach (HttpResponseMessage resposta in recusadas)
        {
            using (resposta)
            {
                await AssegurarProblemaAsync(resposta, HttpStatusCode.Forbidden, "PASSWORD_CHANGE_REQUIRED");
            }
        }

        SessaoAutenticacao depois = await api.SessaoCorrenteAsync(id);
        Assert.Equal(antes.UltimoUsoEm, depois.UltimoUsoEm);
        Assert.Equal(antes.Versao, depois.Versao);
        Assert.Equal(PreferenciaTema.Sistema, (await ContasSinteticas.ContaAsync(A, id)).PreferenciaTema);

        // A lista permitida continua: /tenant, antiforgery, troca da senha e encerramento.
        using (HttpResponseMessage tenant = await cliente.EnviarAsync(HttpMethod.Get, "/api/v1/tenant"))
        {
            Assert.Equal(HttpStatusCode.OK, tenant.StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, await cliente.ObterTokenAsync());
        using (HttpResponseMessage troca = await TrocarSenhaAsync(cliente, ContasSinteticas.SenhaPadraoA, NovaSenha))
        {
            Assert.Equal(HttpStatusCode.NoContent, troca.StatusCode);
        }

        await cliente.ObterTokenAsync();
        using (HttpResponseMessage contexto = await cliente.ContextoAsync())
        {
            await AssegurarSucessoAsync(contexto);
        }

        using HttpResponseMessage logout = await cliente.LogoutAsync();
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
    }

    [Fact]
    public async Task ProvisoriaVencida_SenhaCorreta401SemSessaoNemFalha_SenhaErradaContaFalha()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid id, string email) = await CriarComProvisoriaAsync(Relogio.GetUtcNow().AddDays(7));
        Relogio.Avancar(TimeSpan.FromDays(7).Add(TimeSpan.FromSeconds(1)));
        ClienteAcessoHttp cliente = CriarCliente(api);

        // Act
        using HttpResponseMessage correta = await cliente.LoginAsync(email, ContasSinteticas.SenhaPadraoA);
        int falhasDepoisDaCorreta = (await ContasSinteticas.ContaAsync(A, id)).AccessFailedCount;
        using HttpResponseMessage errada = await cliente.LoginAsync(email, "SenhaErrada#2026x");

        // Assert
        await AssegurarProblemaAsync(correta, HttpStatusCode.Unauthorized, "AUTH_PASSWORD_EXPIRED");
        Assert.DoesNotContain(cliente.UltimoSetCookie, c => c.StartsWith("bps-session=", StringComparison.Ordinal));
        Assert.Equal(0, falhasDepoisDaCorreta);
        await AssegurarProblemaAsync(errada, HttpStatusCode.Unauthorized, "AUTH_INVALID");
        Assert.Equal(1, (await ContasSinteticas.ContaAsync(A, id)).AccessFailedCount);
        Assert.Empty(await ContasSinteticas.SessoesAsync(A, id));
    }

    [Fact]
    public async Task SessaoAbertaComProvisoriaQueVence_TrocaResponde409_EMeContinuaComVencida()
    {
        // Arrange: provisória vence dentro da janela de inatividade da sessão.
        FabricaApiInstalacao api = CriarApi(A);
        (_, string email) = await CriarComProvisoriaAsync(Relogio.GetUtcNow().AddMinutes(10));
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        Relogio.Avancar(TimeSpan.FromMinutes(11));

        // Act
        using HttpResponseMessage troca = await TrocarSenhaAsync(cliente, ContasSinteticas.SenhaPadraoA, NovaSenha);
        using HttpResponseMessage me = await cliente.MeAsync();

        // Assert
        await AssegurarProblemaAsync(troca, HttpStatusCode.Conflict, "CONTA_SENHA_PROVISORIA_VENCIDA");
        Assert.Equal("provisionalExpired", (await AssegurarSucessoAsync(me)).GetProperty("passwordStatus").GetString());
    }

    [Fact]
    public async Task BloqueioAdministrativo_LoginGenerico_ESessaoExistente401()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        string email = ContasSinteticas.NovoEmail("bloqueada");
        Guid id = await ContasSinteticas.CriarContaAsync(A, Relogio, email, ContasSinteticas.SenhaPadraoA);
        ClienteAcessoHttp aberta = CriarCliente(api);
        await aberta.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        await ContasSinteticas.AlterarContaAsync(A, Relogio, id, u => u.Bloquear(Relogio.GetUtcNow(), MotivoSituacaoConta.SuspeitaUsoIndevido));

        // Act
        using HttpResponseMessage me = await aberta.MeAsync();
        using HttpResponseMessage login = await CriarCliente(api).LoginAsync(email, ContasSinteticas.SenhaPadraoA);

        // Assert
        await AssegurarProblemaAsync(me, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
        await AssegurarProblemaAsync(login, HttpStatusCode.Unauthorized, "AUTH_INVALID");
        Assert.Equal(0, (await ContasSinteticas.ContaAsync(A, id)).AccessFailedCount);
    }

    [Fact]
    public async Task UltimoAcesso_GravadoNoLogin_ENaoEmRequisicaoComum()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        string email = ContasSinteticas.NovoEmail("ultimo");
        Guid id = await ContasSinteticas.CriarContaAsync(A, Relogio, email, ContasSinteticas.SenhaPadraoA);
        ClienteAcessoHttp cliente = CriarCliente(api);
        DateTimeOffset instanteLogin = Relogio.GetUtcNow();

        // Act
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        Relogio.Avancar(TimeSpan.FromMinutes(5));
        using HttpResponseMessage contexto = await cliente.ContextoAsync();

        // Assert
        await AssegurarSucessoAsync(contexto);
        Assert.Equal(instanteLogin, (await ContasSinteticas.ContaAsync(A, id)).UltimoAcessoEm);
    }

    [Theory]
    [InlineData(2, HttpStatusCode.Created)]
    [InlineData(3, HttpStatusCode.ServiceUnavailable)]
    public async Task ConflitoAoGravarUltimoAcesso_RepeteAte3VezesAntesDo503(int conflitos, HttpStatusCode esperado)
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        string email = ContasSinteticas.NovoEmail("conflito");
        Guid id = await ContasSinteticas.CriarContaAsync(A, Relogio, email, ContasSinteticas.SenhaPadraoA);
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.ObterTokenAsync();
        api.Falhas.ConflitarProximasGravacoesUsuario(conflitos);

        // Act
        using HttpResponseMessage login = await cliente.LoginAsync(email, ContasSinteticas.SenhaPadraoA, novoToken: false);

        // Assert
        if (esperado == HttpStatusCode.Created)
        {
            Assert.Equal(HttpStatusCode.Created, login.StatusCode);
            Assert.NotNull((await ContasSinteticas.ContaAsync(A, id)).UltimoAcessoEm);
        }
        else
        {
            await AssegurarProblemaAsync(login, esperado, "DEPENDENCY_UNAVAILABLE");
            Assert.Empty(await ContasSinteticas.SessoesAsync(A, id));
            Assert.Null((await ContasSinteticas.ContaAsync(A, id)).UltimoAcessoEm);
        }
    }

    private static Task<HttpResponseMessage> TrocarSenhaAsync(ClienteAcessoHttp cliente, string atual, string nova) =>
        cliente.EnviarAsync(HttpMethod.Put, RotaSenha, JsonSerializer.Serialize(new { currentPassword = atual, newPassword = nova }));

    private async Task<(Guid Id, string Email)> CriarComProvisoriaAsync(DateTimeOffset vencimento)
    {
        string email = ContasSinteticas.NovoEmail("provisoria");
        Guid id = await ContasSinteticas.CriarContaAsync(A, Relogio, email, ContasSinteticas.SenhaPadraoA);
        await ContasSinteticas.AlterarContaAsync(A, Relogio, id, u =>
        {
            u.SenhaProvisoriaAte = vencimento;
            u.PrimeiroAcessoConcluido = false;
        });
        return (id, email);
    }
}

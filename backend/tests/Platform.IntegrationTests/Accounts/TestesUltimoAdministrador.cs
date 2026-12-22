namespace Platform.IntegrationTests.Accounts;

using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application.Access.Operations;
using Platform.Domain.Access;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Platform.IntegrationTests.Support;
using Xunit;

/// <summary>
/// A empresa nunca fica sem administrador ativo, nem com ações
/// simultâneas pela interface ou pela interface e a CLI. Cada teste rebaixa antes os administradores da
/// instalação, compartilhada pela classe.
/// </summary>
/// <remarks>
/// Com os perfis da fundação, quem age sobre um administrador também é administrador ativo; a regra só aparece
/// numa corrida. Para chegar a ela sem corrida, os cenários de alvo único usam o perfil de teste
/// <see cref="TesteContasBase.PerfilCoadministrador"/>, que contém as permissões do administrador sem contar como
/// administrador ativo.
/// </remarks>
public sealed class TestesUltimoAdministrador(FixtureInstalacaoPostgres fixture)
    : TesteContasBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    [Theory]
    [InlineData("change-profile", """{"profile":"usuario"}""")]
    [InlineData("block", """{"reason":"leave"}""")]
    [InlineData("deactivate", """{"reason":"leave"}""")]
    public async Task UltimoAdministradorAtivo_409ENadaMuda(string comando, string corpo)
    {
        // Arrange
        await RebaixarAdministradoresAsync(A);
        FabricaApiInstalacao api = CriarApi(A, ComPerfilGestor());
        (_, ClienteAcessoHttp autor) = await EntrarComPerfilAsync(api, PerfilCoadministrador);
        Guid unico = await CriarAlvoAsync(perfil: CodigosPerfil.Administrador);

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(autor, unico, comando, corpo);

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.Conflict, "CONTA_ULTIMO_ADMINISTRADOR");
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, unico);
        Assert.Equal(CodigosPerfil.Administrador, conta.CodigoPerfil);
        Assert.True(conta.EstaAtivo);
        Assert.Null(conta.BloqueadaEm);
        Assert.Empty(await RegistrosAsync(unico));
    }

    [Fact]
    public async Task BloqueioTemporario_NaoTiraACondicaoDeAdministradorAtivo()
    {
        // Arrange: dois administradores, um deles com bloqueio temporário por tentativas.
        await RebaixarAdministradoresAsync(A);
        FabricaApiInstalacao api = CriarApi(A, ComPerfilGestor());
        (_, ClienteAcessoHttp autor) = await EntrarComPerfilAsync(api, PerfilCoadministrador);
        Guid alvo = await CriarAlvoAsync(perfil: CodigosPerfil.Administrador);
        Guid temporario = await CriarAlvoAsync(perfil: CodigosPerfil.Administrador, ajuste: u => u.LockoutEnd = Relogio.GetUtcNow().AddMinutes(10));

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(autor, alvo, "block", """{"reason":"leave"}""");

        // Assert
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(1, await AdministradoresAtivosAsync([alvo, temporario]));
    }

    [Fact]
    public async Task DoisAdministradoresUmContraOOutro_NoMaximoUmSucedeESobraUmAtivo()
    {
        for (int rodada = 0; rodada < 6; rodada++)
        {
            // Arrange
            await RebaixarAdministradoresAsync(A);
            FabricaApiInstalacao api = CriarApi(A);
            (Guid idPrimeiro, ClienteAcessoHttp primeiro) = await EntrarComPerfilAsync(api);
            (Guid idSegundo, ClienteAcessoHttp segundo) = await EntrarComPerfilAsync(api);
            (string comando, string corpo) = (rodada % 3) switch
            {
                0 => ("deactivate", """{"reason":"other"}"""),
                1 => ("change-profile", """{"profile":"usuario"}"""),
                _ => ("block", """{"reason":"other"}"""),
            };

            // Act
            HttpResponseMessage[] respostas = await Task.WhenAll(
                ComandoAsync(primeiro, idSegundo, comando, corpo),
                ComandoAsync(segundo, idPrimeiro, comando, corpo));

            // Assert: a segunda ação ou perde a sessão (autor já sem acesso) ou cai na regra.
            int sucessos = respostas.Count(r => r.StatusCode == HttpStatusCode.OK);
            Assert.True(sucessos <= 1, $"Rodada {rodada}: {sucessos} ações tiveram sucesso.");
            Assert.All(respostas, r => Assert.Contains(
                r.StatusCode,
                new[] { HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden }));
            Assert.True(await AdministradoresAtivosAsync([idPrimeiro, idSegundo]) >= 1, $"Rodada {rodada}: nenhum administrador ativo.");
            foreach (HttpResponseMessage resposta in respostas)
            {
                resposta.Dispose();
            }
        }
    }

    [Fact]
    public async Task InterfaceECliSimultaneas_SobraUmAdministradorAtivo()
    {
        for (int rodada = 0; rodada < 6; rodada++)
        {
            // Arrange
            await RebaixarAdministradoresAsync(A);
            FabricaApiInstalacao api = CriarApi(A);
            (Guid idPelaInterface, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
            Guid idPelaCli = await CriarAlvoAsync(perfil: CodigosPerfil.Administrador);
            await using EscopoOperacoesTeste cli = EscopoOperacoesTeste.Criar(A, A.StringConexaoOperadorUm, A.LoginOperadorUm, Relogio);

            // Act: a interface desativa o outro administrador e a CLI desativa o autor da interface.
            Task<HttpResponseMessage> pelaInterface = ComandoAsync(cliente, idPelaCli, "deactivate", """{"reason":"other"}""");
            Task<ResultadoOperacao> pelaCli = cli.Servicos.GetRequiredService<CasoUsoDesativarConta>()
                .ExecutarAsync(A.IdTenant, A.IdAmbiente, idPelaInterface, null, TestContext.Current.CancellationToken);
            await Task.WhenAll(pelaInterface, pelaCli);

            // Assert
            using HttpResponseMessage resposta = await pelaInterface;
            bool interfaceSucedeu = resposta.StatusCode == HttpStatusCode.OK;
            Assert.False(interfaceSucedeu && (await pelaCli).Sucesso, $"Rodada {rodada}: as duas desativações tiveram sucesso.");
            Assert.True(await AdministradoresAtivosAsync([idPelaInterface, idPelaCli]) >= 1, $"Rodada {rodada}: nenhum administrador ativo.");
        }
    }

    private async Task<int> AdministradoresAtivosAsync(IEnumerable<Guid> ids)
    {
        int ativos = 0;
        foreach (Guid id in ids)
        {
            UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, id);
            if (conta.EstaAtivo && conta.BloqueadaEm is null && conta.CodigoPerfil == CodigosPerfil.Administrador)
            {
                ativos++;
            }
        }

        return ativos;
    }
}

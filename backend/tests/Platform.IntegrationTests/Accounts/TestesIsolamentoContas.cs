namespace Platform.IntegrationTests.Accounts;

using System.Net;
using System.Text.Json;
using Platform.Domain.Access;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Xunit;

/// <summary>
/// Contas das instalações A e B, com bancos separados, não se veem nem se
/// alteram; o mesmo e-mail existe nas duas.
/// </summary>
public sealed class TestesIsolamentoContas(FixtureInstalacaoPostgres fixture)
    : TesteContasBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    [Fact]
    public async Task MesmoEmailNasDuasEmpresas_CadaContaSoEntraNaPropria()
    {
        // Arrange
        FabricaApiInstalacao apiA = CriarApi(A);
        FabricaApiInstalacao apiB = CriarApi(B);
        (_, ClienteAcessoHttp administradorA) = await EntrarComPerfilAsync(apiA);
        (_, ClienteAcessoHttp administradorB) = await EntrarComPerfilAsync(apiB);
        string email = ContasSinteticas.NovoEmail("compartilhado");

        // Act
        using HttpResponseMessage criadaA = await administradorA.EnviarAsync(HttpMethod.Post, RotaContas, Criacao(email, SenhaProvisoria));
        using HttpResponseMessage criadaB = await administradorB.EnviarAsync(HttpMethod.Post, RotaContas, Criacao(email, OutraSenha));
        using HttpResponseMessage entraA = await CriarCliente(apiA).LoginAsync(email, SenhaProvisoria);
        using HttpResponseMessage senhaDeBEmA = await CriarCliente(apiA).LoginAsync(email, OutraSenha);
        using HttpResponseMessage entraB = await CriarCliente(apiB).LoginAsync(email, OutraSenha);
        using HttpResponseMessage senhaDeAEmB = await CriarCliente(apiB).LoginAsync(email, SenhaProvisoria);

        // Assert
        Guid idA = (await DetalheAsync(criadaA, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        Guid idB = (await DetalheAsync(criadaB, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        Assert.NotEqual(idA, idB);
        Assert.Equal(HttpStatusCode.Created, entraA.StatusCode);
        Assert.Equal(HttpStatusCode.Created, entraB.StatusCode);
        await AssegurarProblemaAsync(senhaDeBEmA, HttpStatusCode.Unauthorized, "AUTH_INVALID");
        await AssegurarProblemaAsync(senhaDeAEmB, HttpStatusCode.Unauthorized, "AUTH_INVALID");
    }

    [Fact]
    public async Task IdDeOutraEmpresa_404ESemAlteracao()
    {
        // Arrange
        FabricaApiInstalacao apiA = CriarApi(A);
        (_, ClienteAcessoHttp administradorA) = await EntrarComPerfilAsync(apiA);
        Guid contaB = await CriarAlvoAsync(B, nome: "Conta de B", ajuste: u => u.PreferenciaTema = PreferenciaTema.Escuro);

        // Act
        using HttpResponseMessage detalhe = await administradorA.EnviarAsync(HttpMethod.Get, RotaConta(contaB));
        using HttpResponseMessage bloqueio = await ComandoAsync(administradorA, contaB, "block", """{"reason":"leave"}""");
        using HttpResponseMessage troca = await ComandoAsync(administradorA, contaB, "change-profile", """{"profile":"administrador"}""");
        using HttpResponseMessage lista = await administradorA.EnviarAsync(HttpMethod.Get, $"{RotaContas}?search=Conta%20de%20B&pageSize=100");

        // Assert
        await AssegurarProblemaAsync(detalhe, HttpStatusCode.NotFound, "CONTA_NAO_ENCONTRADA");
        await AssegurarProblemaAsync(bloqueio, HttpStatusCode.NotFound, "CONTA_NAO_ENCONTRADA");
        await AssegurarProblemaAsync(troca, HttpStatusCode.NotFound, "CONTA_NAO_ENCONTRADA");
        JsonElement pagina = await AssegurarSucessoAsync(lista);
        Assert.DoesNotContain(pagina.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == contaB);
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(B, contaB);
        Assert.Null(conta.BloqueadaEm);
        Assert.Equal(CodigosPerfil.Usuario, conta.CodigoPerfil);
        Assert.Equal(PreferenciaTema.Escuro, conta.PreferenciaTema);
        Assert.Empty(await RegistrosAsync(contaB, B));
    }

    private static string Criacao(string email, string senha) =>
        JsonSerializer.Serialize(new { displayName = "Pessoa Compartilhada", email, profile = CodigosPerfil.Usuario, password = senha });
}

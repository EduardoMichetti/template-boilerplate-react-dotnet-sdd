namespace Platform.IntegrationTests.Http;

using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Domain.Access;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Platform.IntegrationTests.Support;
using Platform.Modules;
using Platform.Operations;
using Xunit;

/// <summary>
/// <c>/context</c> com <c>modules</c> sempre presente e
/// <c>permissionDetails</c> igual a <c>permissions</c>, e composição inválida impedindo a inicialização da API e
/// do host operacional. As permissões vêm do perfil, lidas a cada operação, e o perfil fora
/// do catálogo não dá permissão nenhuma (substituem os casos de concessão inerte).
/// </summary>
public sealed class TestesContextoModulosEPermissoes(FixtureInstalacaoPostgres fixture)
    : TesteHttpBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    [Fact]
    public async Task Contexto_ComComposicaoVazia_TemModulesVazioEPermissionDetailsDaFundacao()
    {
        FabricaApiInstalacao api = CriarApi(A);
        (ClienteAcessoHttp cliente, _) = await EntrarAsync(api);

        using HttpResponseMessage resposta = await cliente.ContextoAsync();

        JsonElement corpo = await AssegurarSucessoAsync(resposta);
        Assert.Equal(JsonValueKind.Array, corpo.GetProperty("modules").ValueKind);
        Assert.Equal(0, corpo.GetProperty("modules").GetArrayLength());
        AssegurarPermissoes(corpo, [CodigosPermissao.FundacaoContextoLer]);
        JsonElement detalhe = Assert.Single(corpo.GetProperty("permissionDetails").EnumerateArray());
        Assert.Equal("Consultar o próprio contexto de acesso", detalhe.GetProperty("description").GetString());
    }

    [Fact]
    public async Task TrocaDePerfil_ValeNaProximaOperacaoSemNovaSessao()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (ClienteAcessoHttp cliente, Guid idUsuario) = await EntrarAsync(api);
        using HttpResponseMessage antes = await cliente.ContextoAsync();
        AssegurarPermissoes(await AssegurarSucessoAsync(antes), [CodigosPermissao.FundacaoContextoLer]);

        // Act
        await ContasSinteticas.DefinirPerfilAsync(A, Relogio, idUsuario, CodigosPerfil.Administrador);
        using HttpResponseMessage depois = await cliente.ContextoAsync();

        // Assert
        AssegurarPermissoes(
            await AssegurarSucessoAsync(depois),
            [CodigosPermissao.FundacaoContasGerenciar, CodigosPermissao.FundacaoContasLer, CodigosPermissao.FundacaoContextoLer]);
    }

    [Fact]
    public async Task PerfilForaDoCatalogo_NaoAutorizaContexto()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        string email = ContasSinteticas.NovoEmail("sem-perfil");
        await ContasSinteticas.CriarContaAsync(A, Relogio, email, ContasSinteticas.SenhaPadraoA, conceder: false);
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);

        // Act
        using HttpResponseMessage resposta = await cliente.ContextoAsync();

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.Forbidden, "TENANT_ACCESS_DENIED");
    }

    [Theory]
    [InlineData("foundation", "MODULO_ID_RESERVADO")]
    [InlineData("Modulo.Invalido", "MODULO_ID_INVALIDO")]
    public void Api_ComComposicaoInvalida_NaoInicia(string idModulo, string codigo)
    {
        FabricaApiInstalacao api = CriarApi(A, new OpcoesFabricaApi
        {
            ServicosTeste = s => s.AddSingleton<IModulo>(ModuloDeclarativoTeste.ComId(idModulo)),
        });

        string diagnostico = api.ExigirFalhaInicializacao();

        Assert.Contains(codigo, diagnostico, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HostOperacional_ComComposicaoInvalida_EncerraComExitNaoZeroAntesDeConectar()
    {
        // Porta fechada: se a validação tentasse conectar, falharia com erro de conexão, não de composição.
        string conexaoInacessivel = new Npgsql.NpgsqlConnectionStringBuilder(A.StringConexaoOperadorUm) { Host = "127.0.0.1", Port = 1, Timeout = 1 }.ConnectionString;
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            A, conexaoInacessivel, A.LoginOperadorUm, Relogio,
            substituirServicos: s => s.AddSingleton<IModulo>(ModuloDeclarativoTeste.ComId("foundation")));
        using StringWriter erro = new();

        int codigoSaida = ServicosHostOperacoes.ValidarComposicaoModulos(escopo.Servicos, erro);

        Assert.NotEqual(0, codigoSaida);
        Assert.Contains("MODULO_ID_RESERVADO", erro.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Host=", erro.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HostOperacional_ComComposicaoDaBase_EValido()
    {
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(A, A.StringConexaoOperadorUm, A.LoginOperadorUm, Relogio);
        using StringWriter erro = new();

        Assert.Equal(0, ServicosHostOperacoes.ValidarComposicaoModulos(escopo.Servicos, erro));
        Assert.Empty(erro.ToString());
    }

    private static void AssegurarPermissoes(JsonElement corpo, string[] esperadas)
    {
        string[] permissoes = corpo.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).ToArray();
        string[] detalhes = corpo.GetProperty("permissionDetails").EnumerateArray().Select(p => p.GetProperty("code").GetString()!).ToArray();
        Assert.Equal(esperadas, permissoes);
        Assert.Equal(permissoes, detalhes);
        Assert.Equal(detalhes.Order(StringComparer.Ordinal), detalhes);
        Assert.All(corpo.GetProperty("permissionDetails").EnumerateArray(), d =>
            Assert.True(DefinicaoPermissao.DescricaoValida(d.GetProperty("description").GetString())));
    }

    private async Task<(ClienteAcessoHttp Cliente, Guid IdUsuario)> EntrarAsync(FabricaApiInstalacao api)
    {
        string email = ContasSinteticas.NovoEmail("modulos");
        Guid id = await ContasSinteticas.CriarContaAsync(A, Relogio, email, ContasSinteticas.SenhaPadraoA);
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        return (cliente, id);
    }
}

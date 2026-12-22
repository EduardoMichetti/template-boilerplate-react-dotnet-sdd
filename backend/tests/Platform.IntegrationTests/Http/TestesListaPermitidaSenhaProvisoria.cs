namespace Platform.IntegrationTests.Http;

using App.Api.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Xunit;

/// <summary>
/// Teste de arquitetura sobre os endpoints da API composta (fundação e módulo
/// sintético). Toda rota protegida registra o filtro da senha provisória (padrão negar) e a liberação fica
/// exatamente nas cinco rotas da lista permitida. Saúde e interface estática não são protegidas e ficam fora. Fica nos testes
/// de integração porque só a fábrica daqui compõe o módulo sintético.
/// </summary>
public sealed class TestesListaPermitidaSenhaProvisoria(FixtureInstalacaoPostgres fixture)
    : TesteHttpBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    private static readonly string[] ListaPermitida =
    [
        "DELETE /api/v1/sessions/current",
        "GET /api/v1/antiforgery-token",
        "GET /api/v1/me",
        "GET /api/v1/tenant",
        "PUT /api/v1/me/password",
    ];

    [Fact]
    public void RotasProtegidas_TodasComOFiltro_ELiberacaoSoNaListaDeD59()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A, new OpcoesFabricaApi { ComModuloSintetico = true });
        RouteEndpoint[] rotas = [.. api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()];

        // Act
        RouteEndpoint[] protegidas = [.. rotas.Where(r => r.Metadata.GetMetadata<IAuthorizeData>() is not null)];
        string[] semFiltro = [.. protegidas.Where(r => r.Metadata.GetMetadata<ExigeSenhaDefinitiva>() is null).Select(Descrever)];
        string[] liberadas = [.. rotas.Where(r => r.Metadata.GetMetadata<LiberadaComSenhaProvisoria>() is not null).Select(Descrever).Order(StringComparer.Ordinal)];

        // Assert
        Assert.Contains(protegidas, r => r.RoutePattern.RawText!.StartsWith("/api/v1/modules/", StringComparison.Ordinal));
        Assert.Contains(protegidas, r => Descrever(r) == "GET /api/v1/context");
        Assert.Empty(semFiltro);
        Assert.Equal(ListaPermitida, liberadas);
        Assert.DoesNotContain(rotas, r => r.RoutePattern.RawText!.StartsWith("/health", StringComparison.Ordinal) && r.Metadata.GetMetadata<IAuthorizeData>() is not null);
    }

    private static string Descrever(RouteEndpoint rota)
    {
        string metodo = rota.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Single() ?? "*";
        return $"{metodo} {rota.RoutePattern.RawText}";
    }
}

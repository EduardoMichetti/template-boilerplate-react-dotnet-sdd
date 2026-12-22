namespace Platform.IntegrationTests.Modules;

using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using App.Composition;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application.Access.Operations;
using Platform.Application.Access.Ports;
using Platform.Domain.Access;
using Platform.Domain.Tenancy;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Platform.IntegrationTests.Support;
using Teste.ModuloSintetico;
using Teste.ModuloSintetico.Contracts;
using Xunit;

/// <summary>
/// A mesma fundação executada sem módulos e com o módulo
/// sintético <c>teste-sintetico</c>. Sem o módulo, a operação não existe e o perfil <c>usuario</c> só tem a
/// fundação; com o módulo, a inclusão declarada leva a permissão ao perfil <c>usuario</c> sem migração,
/// a operação responde conforme a permissão e o fluxo comum da fundação (tenant, sessão, instalação ativa,
/// registro de uso) e o catálogo efetivo o anuncia. O OpenAPI servido é idêntico nas duas variantes e o módulo
/// segue as regras de referência de módulos. Não há concessão individual.
/// </summary>
public sealed class TestesVariantesSc004(FixtureInstalacaoPostgres fixture)
    : TesteHttpBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    private const string RotaEco = "/api/v1/modules/teste-sintetico/eco";

    private static readonly OpcoesFabricaApi ComModulo = new() { ComModuloSintetico = true };

    // ----- Variante sem módulos -----
    [Fact]
    public async Task SemModulo_OperacaoInexistente_404JsonNoStore()
    {
        FabricaApiInstalacao api = CriarApi(A);
        (ClienteAcessoHttp cliente, _) = await EntrarAsync(api);

        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Get, RotaEco);

        await AssegurarProblemaAsync(resposta, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task SemModulo_ContextoSemModulosEPerfilSoComAFundacao()
    {
        FabricaApiInstalacao api = CriarApi(A);
        (ClienteAcessoHttp cliente, _) = await EntrarAsync(api);

        using HttpResponseMessage resposta = await cliente.ContextoAsync();

        JsonElement corpo = await AssegurarSucessoAsync(resposta);
        Assert.Equal(0, corpo.GetProperty("modules").GetArrayLength());
        Assert.Equal([CodigosPermissao.FundacaoContextoLer], Textos(corpo.GetProperty("permissions")));
        Assert.Equal([CodigosPermissao.FundacaoContextoLer], Codigos(corpo.GetProperty("permissionDetails")));
    }

    // ----- Variante com o módulo sintético -----
    [Fact]
    public async Task ComModulo_PerfilUsuario_200ComEcoNoStore()
    {
        FabricaApiInstalacao api = CriarApi(A, ComModulo);
        (ClienteAcessoHttp cliente, _) = await EntrarAsync(api);
        api.ComandosSql.Clear();

        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Get, RotaEco);

        JsonElement corpo = await AssegurarSucessoAsync(resposta);
        Assert.Equal("application/json", resposta.Content.Headers.ContentType?.MediaType);
        Assert.Equal("""{"eco":"ok"}""", corpo.GetRawText());

        // Permissão conferida no grupo e reaproveitada pelo filtro da rota: uma única leitura da conta com o perfil.
        Assert.Single(api.ComandosSql, sql => sql.Contains("\"CodigoPerfil\"", StringComparison.Ordinal)
            && sql.Contains("\"NomeExibicao\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ComModulo_PerfilSemAPermissaoDoModulo_403()
    {
        FabricaApiInstalacao api = CriarApi(A, ComModulo);
        (ClienteAcessoHttp cliente, _) = await EntrarAsync(api, conceder: false);

        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Get, RotaEco);

        await AssegurarProblemaAsync(resposta, HttpStatusCode.Forbidden, "TENANT_ACCESS_DENIED");
    }

    [Fact]
    public async Task ComModulo_SemSessao_401()
    {
        FabricaApiInstalacao api = CriarApi(A, ComModulo);
        ClienteAcessoHttp anonimo = CriarCliente(api);

        using HttpResponseMessage resposta = await anonimo.EnviarAsync(HttpMethod.Get, RotaEco);

        await AssegurarProblemaAsync(resposta, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
    }

    [Fact]
    public async Task ComModulo_SemCabecalhoTenant_400()
    {
        FabricaApiInstalacao api = CriarApi(A, ComModulo);
        (ClienteAcessoHttp cliente, _) = await EntrarAsync(api);
        cliente.IdTenant = null;

        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Get, RotaEco);

        await AssegurarProblemaAsync(resposta, HttpStatusCode.BadRequest, "TENANT_REQUIRED");
    }

    [Fact]
    public async Task ComModulo_InstalacaoInativa_409()
    {
        FabricaApiInstalacao api = CriarApi(A, ComModulo);
        (ClienteAcessoHttp cliente, _) = await EntrarAsync(api);
        ClienteAcessoHttp duranteInativacao = CriarClienteInativo(api, cliente);

        using HttpResponseMessage resposta = await duranteInativacao.EnviarAsync(HttpMethod.Get, RotaEco);

        await AssegurarProblemaAsync(resposta, HttpStatusCode.Conflict, "TENANT_UNAVAILABLE");
    }

    [Fact]
    public async Task ComModulo_RegistroDeUso_GravadoApos60sENaoGravadoNasNegadas()
    {
        FabricaApiInstalacao api = CriarApi(A, ComModulo);
        (ClienteAcessoHttp cliente, Guid idUsuario) = await EntrarAsync(api, conceder: false);

        // Negadas depois de 2 min (≥ 60 s desde o login): 403 sem a permissão e 409 com instalação inativa.
        Relogio.DefinirAgora(InstanteInicial.AddMinutes(2));
        using (HttpResponseMessage semPermissao = await cliente.EnviarAsync(HttpMethod.Get, RotaEco))
        {
            await AssegurarProblemaAsync(semPermissao, HttpStatusCode.Forbidden, "TENANT_ACCESS_DENIED");
        }

        await ContasSinteticas.DefinirPerfilAsync(A, Relogio, idUsuario, CodigosPerfil.Usuario);
        using (HttpResponseMessage inativa = await CriarClienteInativo(api, cliente).EnviarAsync(HttpMethod.Get, RotaEco))
        {
            await AssegurarProblemaAsync(inativa, HttpStatusCode.Conflict, "TENANT_UNAVAILABLE");
        }

        SessaoAutenticacao aposNegadas = await api.SessaoCorrenteAsync(idUsuario);
        Assert.Equal(InstanteInicial, aposNegadas.UltimoUsoEm);
        Assert.Equal(1, aposNegadas.Versao);

        // Aceita após ≥ 60 s: grava o uso.
        Relogio.DefinirAgora(InstanteInicial.AddMinutes(3));
        using (HttpResponseMessage aceita = await cliente.EnviarAsync(HttpMethod.Get, RotaEco))
        {
            await AssegurarSucessoAsync(aceita);
            Assert.Empty(cliente.UltimoSetCookie);
        }

        SessaoAutenticacao aposAceita = await api.SessaoCorrenteAsync(idUsuario);
        Assert.Equal(InstanteInicial.AddMinutes(3), aposAceita.UltimoUsoEm);
        Assert.Equal(2, aposAceita.Versao);

        // Aceita antes de completar 60 s do último uso: não grava de novo.
        Relogio.DefinirAgora(InstanteInicial.AddMinutes(3).AddSeconds(59));
        using (HttpResponseMessage dentroDoMinuto = await cliente.EnviarAsync(HttpMethod.Get, RotaEco))
        {
            await AssegurarSucessoAsync(dentroDoMinuto);
        }

        SessaoAutenticacao final = await api.SessaoCorrenteAsync(idUsuario);
        Assert.Equal(InstanteInicial.AddMinutes(3), final.UltimoUsoEm);
        Assert.Equal(2, final.Versao);
    }

    [Fact]
    public async Task ComModulo_ContextoListaModuloEDescricaoDaPermissao()
    {
        FabricaApiInstalacao api = CriarApi(A, ComModulo);
        (ClienteAcessoHttp cliente, _) = await EntrarAsync(api);

        using HttpResponseMessage resposta = await cliente.ContextoAsync();

        JsonElement corpo = await AssegurarSucessoAsync(resposta);
        JsonElement modulo = Assert.Single(corpo.GetProperty("modules").EnumerateArray());
        Assert.Equal("teste-sintetico", modulo.GetProperty("id").GetString());
        JsonElement contrato = Assert.Single(modulo.GetProperty("contracts").EnumerateArray());
        Assert.Equal("teste-sintetico.eco", contrato.GetProperty("id").GetString());
        Assert.Equal(1, contrato.GetProperty("majorVersion").GetInt32());

        string[] esperadas = [CodigosPermissao.FundacaoContextoLer, ContratoModuloSintetico.PermissaoEcoLer];
        Assert.Equal(esperadas, Textos(corpo.GetProperty("permissions")));
        Assert.Equal(esperadas, Codigos(corpo.GetProperty("permissionDetails")));
        JsonElement detalhe = corpo.GetProperty("permissionDetails").EnumerateArray()
            .Single(d => d.GetProperty("code").GetString() == ContratoModuloSintetico.PermissaoEcoLer);
        Assert.Equal("Ler o eco sintético de teste", detalhe.GetProperty("description").GetString());
    }

    [Fact]
    public async Task ComModulo_HostOperacionalTrocaPerfilEOCatalogoIncluiAPermissaoDoModulo()
    {
        // Arrange
        Guid idUsuario = await ContasSinteticas.CriarContaAsync(
            A, Relogio, ContasSinteticas.NovoEmail("com-modulo-op"), ContasSinteticas.SenhaPadraoA, conceder: false);
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            A, A.StringConexaoOperadorUm, A.LoginOperadorUm, Relogio, comModuloSintetico: true);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoTrocarPerfil>().ExecutarAsync(
            A.IdTenant, A.IdAmbiente, idUsuario, CodigosPerfil.Usuario, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(resultado.Sucesso, $"Trocar perfil falhou: {resultado.Codigo} - {resultado.MensagemDiagnostico}");
        Assert.Equal(CodigosPerfil.Usuario, (await ContasSinteticas.ContaAsync(A, idUsuario)).CodigoPerfil);
        ICatalogoPerfis perfis = escopo.Servicos.GetRequiredService<ICatalogoPerfis>();
        Assert.Contains(ContratoModuloSintetico.PermissaoEcoLer, perfis.PermissoesDo(CodigosPerfil.Usuario));
        Assert.Contains(ContratoModuloSintetico.PermissaoEcoLer, perfis.PermissoesDo(CodigosPerfil.Administrador));
    }

    // ----- Fundação inalterada e referências -----
    [Fact]
    public async Task OpenApiServido_IdenticoSemEComModulo()
    {
        string sem = await OpenApiNormalizadoAsync(CriarApi(A));
        string com = await OpenApiNormalizadoAsync(CriarApi(A, ComModulo));

        Assert.Equal(sem, com);
        Assert.DoesNotContain("teste-sintetico", com, StringComparison.Ordinal);
        Assert.DoesNotContain("/api/v1/modules", com, StringComparison.Ordinal);
    }

    [Fact]
    public void ModuloSintetico_PassaNasRegrasDeReferenciaDeT185()
    {
        string raizModulos = Path.Combine(ObterRaizBackend(), "tests", "Modules");
        string[] permitidosContratos = ["Platform.Domain", "Platform.Modules"];
        string[] permitidosImplementacao = ["Platform.Modules", "Teste.ModuloSintetico.Contracts"];

        Assert.Equal(permitidosContratos, ReferenciasProjeto(Path.Combine(raizModulos, "Teste.ModuloSintetico.Contracts", "Teste.ModuloSintetico.Contracts.csproj")));
        Assert.Equal(permitidosImplementacao, ReferenciasProjeto(Path.Combine(raizModulos, "Teste.ModuloSintetico", "Teste.ModuloSintetico.csproj")));
        Assert.True(File.Exists(Path.Combine(raizModulos, "Teste.ModuloSintetico.Contracts", "contracts", "openapi.json")), "Contrato versionado do módulo ausente.");

        // Assemblies compilados: só a abstração, as camadas, o próprio contrato e o framework.
        string[] permitidosAssembly = ["Platform.Modules", "Platform.Application", "Platform.Domain", "Teste.ModuloSintetico.Contracts"];
        foreach (Assembly assembly in new[] { typeof(ModuloSintetico).Assembly, typeof(ContratoModuloSintetico).Assembly })
        {
            Assert.All(assembly.GetReferencedAssemblies(), referencia => Assert.True(
                permitidosAssembly.Contains(referencia.Name, StringComparer.Ordinal)
                    || referencia.Name is "System" or "netstandard"
                    || referencia.Name!.StartsWith("System.", StringComparison.Ordinal)
                    || referencia.Name.StartsWith("Microsoft.AspNetCore.", StringComparison.Ordinal)
                    || referencia.Name.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal),
                $"{assembly.GetName().Name} referencia {referencia.Name}."));
        }

        // A composição distribuída e os hosts não conhecem o módulo sintético.
        Assert.Empty(ComposicaoModulos.Modulos);
        foreach (Assembly distribuido in new[] { typeof(ComposicaoModulos).Assembly, typeof(Program).Assembly, typeof(Platform.Operations.ServicosHostOperacoes).Assembly })
        {
            Assert.DoesNotContain(distribuido.GetReferencedAssemblies(), r => r.Name!.StartsWith("Teste.", StringComparison.Ordinal));
        }
    }

    private static string[] Textos(JsonElement lista) => lista.EnumerateArray().Select(p => p.GetString()!).ToArray();

    private static string[] Codigos(JsonElement detalhes) => detalhes.EnumerateArray().Select(p => p.GetProperty("code").GetString()!).ToArray();

    private static async Task<string> OpenApiNormalizadoAsync(FabricaApiInstalacao api)
    {
        using HttpClient cliente = api.CreateClient();
        using HttpResponseMessage resposta = await cliente.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        JsonNode documento = JsonNode.Parse(await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
        return Ordenar(documento)!.ToJsonString();
    }

    // Normalização: chaves de objeto em ordem ordinal (a ordem de arrays é preservada).
    private static JsonNode? Ordenar(JsonNode? no) => no switch
    {
        JsonObject objeto => new JsonObject(objeto
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => KeyValuePair.Create(p.Key, Ordenar(p.Value)))),
        JsonArray lista => new JsonArray(lista.Select(Ordenar).ToArray()),
        null => null,
        _ => no.DeepClone(),
    };

    private static string[] ReferenciasProjeto(string csproj) =>
        XDocument.Load(csproj).Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension((r.Attribute("Include")?.Value ?? string.Empty).Replace('\\', '/')))
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static string ObterRaizBackend()
    {
        string? diretorio = AppContext.BaseDirectory;
        while (diretorio is not null)
        {
            string candidato = Path.Combine(diretorio, "backend");
            if (File.Exists(Path.Combine(candidato, "Boilerplate.slnx")))
            {
                return candidato;
            }

            diretorio = Directory.GetParent(diretorio)?.FullName;
        }

        throw new InvalidOperationException("Raiz do backend não localizada.");
    }

    private ClienteAcessoHttp CriarClienteInativo(FabricaApiInstalacao ativa, ClienteAcessoHttp origem)
    {
        FabricaApiInstalacao inativa = CriarApi(A, new OpcoesFabricaApi
        {
            ComModuloSintetico = true,
            Estado = EstadoTenant.Inativo,
            DiretorioChaves = ativa.DiretorioChaves,
        });
        ClienteAcessoHttp destino = CriarCliente(inativa);
        foreach ((string nome, string valor) in origem.Cookies)
        {
            destino.Cookies[nome] = valor;
        }

        destino.TokenCsrf = origem.TokenCsrf;
        return destino;
    }

    private async Task<(ClienteAcessoHttp Cliente, Guid IdUsuario)> EntrarAsync(FabricaApiInstalacao api, bool conceder = true)
    {
        string email = ContasSinteticas.NovoEmail("sc004");
        Guid id = await ContasSinteticas.CriarContaAsync(A, Relogio, email, ContasSinteticas.SenhaPadraoA, conceder);
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        return (cliente, id);
    }
}

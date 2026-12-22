namespace Platform.IntegrationTests.Load;

using System.Diagnostics;
using System.Globalization;
using System.Net;
using Npgsql;
using Platform.Domain.Access;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Xunit;

/// <summary>
/// Com 5.000 contas sintéticas, 100 medições da primeira página e de buscas variadas pela
/// API; p95 ≤ 1 s no PostgreSQL do Testcontainers, o ambiente de validação desta meta. O resultado (p50, p95)
/// vai para a saída do teste e para <c>bps-carga-lista-contas.txt</c> no diretório temporário, para o checkpoint.
/// </summary>
public sealed class TestesCargaListaContas(FixtureInstalacaoPostgres fixture)
    : TesteHttpBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    private const int QuantidadeContas = 5_000;
    private const int Medicoes = 100;
    private static readonly TimeSpan Meta = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task ListaComCincoMilContas_P95AteUmSegundo()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        const string Marca = "carga";
        await SuporteCargaSintetica.InserirContasSinteticasAsync(A, QuantidadeContas, Marca, Relogio.GetUtcNow(), cancelamento);
        string conexaoComPool = new NpgsqlConnectionStringBuilder(A.StringConexaoExecucao) { Pooling = true, MaxPoolSize = 20 }.ConnectionString;
        FabricaApiInstalacao api = CriarApi(A, new OpcoesFabricaApi
        {
            Extras = new Dictionary<string, string?> { ["StringsConexao:BancoApp"] = conexaoComPool },
        });
        string email = ContasSinteticas.NovoEmail("carga.admin");
        Guid autor = await ContasSinteticas.CriarContaAsync(A, Relogio, email, ContasSinteticas.SenhaPadraoA);
        await ContasSinteticas.DefinirPerfilAsync(A, Relogio, autor, CodigosPerfil.Administrador);
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        string[] consultas =
        [
            string.Empty,
            "search=ana",
            "search=SOUZA",
            "search=03217",
            "search=joao.0",
            "status=blocked",
            "status=deactivated&sort=lastAccess",
            "profile=administrador",
            "lastAccess=over90&sort=lastAccess",
            "lastAccess=never&page=3",
            "search=carga&page=200",
            "search=lima&status=active&pageSize=100",
        ];

        // Aquecimento: compila consultas e abre o pool.
        foreach (string consulta in consultas)
        {
            using HttpResponseMessage aquecimento = await cliente.EnviarAsync(HttpMethod.Get, $"/api/v1/accounts?{consulta}");
            Assert.Equal(HttpStatusCode.OK, aquecimento.StatusCode);
        }

        // Act
        List<double> tempos = [];
        for (int i = 0; i < Medicoes; i++)
        {
            string consulta = i % 2 == 0 ? string.Empty : consultas[(i / 2) % consultas.Length];
            Stopwatch cronometro = Stopwatch.StartNew();
            using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Get, $"/api/v1/accounts?{consulta}");
            _ = await resposta.Content.ReadAsByteArrayAsync(cancelamento);
            cronometro.Stop();
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            tempos.Add(cronometro.Elapsed.TotalMilliseconds);
        }

        // Assert
        tempos.Sort();
        double p50 = Percentil(tempos, 0.50);
        double p95 = Percentil(tempos, 0.95);
        string resumo = string.Create(
            CultureInfo.InvariantCulture,
            $"Carga da lista de contas: {QuantidadeContas} contas, {Medicoes} medições; p50 = {p50:F1} ms; p95 = {p95:F1} ms; máximo = {tempos[^1]:F1} ms");
        TestContext.Current.TestOutputHelper?.WriteLine(resumo);
        await File.WriteAllTextAsync(Path.Combine(Path.GetTempPath(), "bps-carga-lista-contas.txt"), resumo, cancelamento);
        Assert.True(p95 <= Meta.TotalMilliseconds, resumo);
    }

    private static double Percentil(List<double> ordenados, double fracao)
    {
        int indice = (int)Math.Ceiling(fracao * ordenados.Count) - 1;
        return ordenados[Math.Clamp(indice, 0, ordenados.Count - 1)];
    }
}

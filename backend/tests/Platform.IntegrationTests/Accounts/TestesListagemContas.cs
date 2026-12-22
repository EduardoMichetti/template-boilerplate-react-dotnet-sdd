namespace Platform.IntegrationTests.Accounts;

using System.Net;
using System.Text.Json;
using Platform.Domain.Access;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Xunit;

/// <summary>
/// Busca, filtros, ordem e paginação no banco; itens e
/// detalhe com os campos do contrato. Cada teste isola as próprias contas por uma marca única no nome.
/// </summary>
public sealed class TestesListagemContas(FixtureInstalacaoPostgres fixture)
    : TesteContasBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    [Fact]
    public async Task Busca_PorParteDoNomeOuDoEmail_SemDistincaoDeCaixa()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string marca = Marca();
        Guid porNome = await CriarAlvoAsync(nome: $"Ana {marca} Souza");
        Guid porEmail = await CriarAlvoAsync(nome: "Bruno Lima", email: $"bruno.{marca}@exemplo.test");
        await CriarAlvoAsync(nome: "Carla Nunes");

        // Act
        JsonElement pagina = await ListarAsync(cliente, $"search={marca.ToUpperInvariant()}");

        // Assert
        Assert.Equal(new[] { porNome, porEmail }.Order(), Ids(pagina).Order());
        Assert.Equal(2, pagina.GetProperty("totalItems").GetInt32());
    }

    [Theory]
    [InlineData("_", "x")]
    [InlineData("%", "zz")]
    [InlineData("\\", "")]
    public async Task Busca_CuringasEscapados(string curinga, string substituto)
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string marca = Marca();
        Guid literal = await CriarAlvoAsync(nome: $"{marca}{curinga}fim");
        await CriarAlvoAsync(nome: $"{marca}{substituto}fim");

        // Act
        JsonElement pagina = await ListarAsync(cliente, $"search={Uri.EscapeDataString($"{marca}{curinga}fim")}");

        // Assert
        Assert.Equal([literal], Ids(pagina));
    }

    [Fact]
    public async Task Filtros_SituacaoPerfilEUltimoAcesso()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string marca = Marca();
        DateTimeOffset agora = Relogio.GetUtcNow();
        Guid recente = await CriarAlvoAsync(nome: $"{marca} recente", ajuste: u => u.UltimoAcessoEm = agora.AddDays(-10));
        Guid ha40 = await CriarAlvoAsync(nome: $"{marca} ha40", ajuste: u => u.UltimoAcessoEm = agora.AddDays(-40));
        Guid ha100 = await CriarAlvoAsync(nome: $"{marca} ha100", perfil: CodigosPerfil.Administrador, ajuste: u => u.UltimoAcessoEm = agora.AddDays(-100));
        Guid nunca = await CriarAlvoAsync(nome: $"{marca} nunca", primeiroAcessoConcluido: false);
        Guid desconhecido = await CriarAlvoAsync(nome: $"{marca} desconhecido");
        Guid bloqueada = await CriarAlvoAsync(nome: $"{marca} bloqueada", ajuste: u => u.Bloquear(agora, MotivoSituacaoConta.Afastamento));
        Guid temporaria = await CriarAlvoAsync(nome: $"{marca} temporaria", ajuste: u => u.LockoutEnd = agora.AddMinutes(10));
        Guid vencida = await CriarAlvoAsync(nome: $"{marca} vencida", ajuste: u => u.LockoutEnd = agora.AddMinutes(-1));
        Guid desativada = await CriarAlvoAsync(nome: $"{marca} desativada", ajuste: u =>
        {
            u.Bloquear(agora, MotivoSituacaoConta.Outro);
            u.Desativar(agora, MotivoSituacaoConta.Desligamento);
        });

        // Act
        Guid[] ativas = Ids(await ListarAsync(cliente, $"search={marca}&status=active"));
        Guid[] bloqueadas = Ids(await ListarAsync(cliente, $"search={marca}&status=blocked"));
        Guid[] desativadas = Ids(await ListarAsync(cliente, $"search={marca}&status=deactivated"));
        Guid[] administradores = Ids(await ListarAsync(cliente, $"search={marca}&profile=administrador"));
        Guid[] semAcesso = Ids(await ListarAsync(cliente, $"search={marca}&lastAccess=never"));
        Guid[] mais30 = Ids(await ListarAsync(cliente, $"search={marca}&lastAccess=over30"));
        Guid[] mais90 = Ids(await ListarAsync(cliente, $"search={marca}&lastAccess=over90"));
        Guid[] combinado = Ids(await ListarAsync(cliente, $"search={marca}&status=active&lastAccess=over30&profile=usuario"));

        // Assert
        Assert.Equal(new[] { recente, ha40, ha100, nunca, desconhecido, vencida }.Order(), ativas.Order());
        Assert.Equal(new[] { bloqueada, temporaria }.Order(), bloqueadas.Order());
        Assert.Equal([desativada], desativadas);
        Assert.Equal([ha100], administradores);
        Assert.Equal([nunca], semAcesso);
        Assert.Equal(new[] { ha40, ha100 }.Order(), mais30.Order());
        Assert.Equal([ha100], mais90);
        Assert.Equal([ha40], combinado);
    }

    [Fact]
    public async Task Ordem_PorNomeEPorUltimoAcesso_DesempatePorId()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string marca = Marca();
        DateTimeOffset agora = Relogio.GetUtcNow();
        Guid carla = await CriarAlvoAsync(nome: $"{marca} Carla", ajuste: u => u.UltimoAcessoEm = agora.AddDays(-1));
        Guid ana2 = await CriarAlvoAsync(nome: $"{marca} Ana", ajuste: u => u.UltimoAcessoEm = agora.AddDays(-5));
        Guid bruno = await CriarAlvoAsync(nome: $"{marca} Bruno", primeiroAcessoConcluido: false);
        Guid ana1 = await CriarAlvoAsync(nome: $"{marca} Ana", ajuste: u => u.UltimoAcessoEm = agora.AddDays(-5));
        Guid[] anas = [.. new[] { ana2, ana1 }.Order()];

        // Act
        Guid[] porNome = Ids(await ListarAsync(cliente, $"search={marca}"));
        Guid[] porUltimoAcesso = Ids(await ListarAsync(cliente, $"search={marca}&sort=lastAccess"));

        // Assert: nome crescente; último acesso do mais antigo ao mais recente, sem registro primeiro.
        Assert.Equal([anas[0], anas[1], bruno, carla], porNome);
        Assert.Equal([bruno, anas[0], anas[1], carla], porUltimoAcesso);
    }

    [Fact]
    public async Task Paginacao_20PorPadrao_PaginaAlemDaUltimaVaziaComTotais()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string marca = Marca();
        List<Guid> ids = [];
        for (int i = 0; i < 23; i++)
        {
            ids.Add(await CriarAlvoAsync(nome: $"{marca} {i:D2}"));
        }

        // Act
        JsonElement primeira = await ListarAsync(cliente, $"search={marca}");
        JsonElement segunda = await ListarAsync(cliente, $"search={marca}&page=2");
        JsonElement alem = await ListarAsync(cliente, $"search={marca}&page=3");
        JsonElement porCinco = await ListarAsync(cliente, $"search={marca}&page=2&pageSize=5");

        // Assert
        Assert.Equal(ids.Take(20), Ids(primeira));
        Assert.Equal((1, 20, 23, 2), Totais(primeira));
        Assert.Equal(ids.Skip(20), Ids(segunda));
        Assert.Empty(Ids(alem));
        Assert.Equal((3, 20, 23, 2), Totais(alem));
        Assert.Equal(ids.Skip(5).Take(5), Ids(porCinco));
        Assert.Equal((2, 5, 23, 5), Totais(porCinco));
    }

    [Fact]
    public async Task Item_CamposDoContrato()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string marca = Marca();
        DateTimeOffset agora = Relogio.GetUtcNow();
        string email = $"item.{marca}@exemplo.test";
        Guid registrada = await CriarAlvoAsync(nome: $"{marca} registrada", email: email, ajuste: u => u.UltimoAcessoEm = agora.AddDays(-2));
        Guid provisoria = await CriarAlvoAsync(nome: $"{marca} provisoria", primeiroAcessoConcluido: false, ajuste: u => u.LockoutEnd = agora.AddMinutes(7));
        Guid vencida = await CriarAlvoAsync(nome: $"{marca} vencida", ajuste: u => u.SenhaProvisoriaAte = agora.AddSeconds(-1));
        Guid suporte = await CriarAlvoAsync(nome: $"{marca} suporte", perfil: CodigosPerfil.Administrador, suporte: true);

        // Act
        Dictionary<Guid, JsonElement> itens = (await ListarAsync(cliente, $"search={marca}"))
            .GetProperty("items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("id").GetGuid());

        // Assert
        JsonElement r = itens[registrada];
        Assert.Equal($"{marca} registrada", r.GetProperty("displayName").GetString());
        Assert.Equal(email, r.GetProperty("email").GetString());
        Assert.Equal(CodigosPerfil.Usuario, r.GetProperty("profile").GetProperty("code").GetString());
        Assert.Equal("Usuário", r.GetProperty("profile").GetProperty("name").GetString());
        Assert.Equal("active", r.GetProperty("status").GetString());
        Assert.False(r.TryGetProperty("temporaryBlockUntil", out _));
        Assert.False(r.GetProperty("isSupport").GetBoolean());
        Assert.Equal("definitive", r.GetProperty("passwordStatus").GetString());
        Assert.Equal(agora, r.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal("recorded", r.GetProperty("lastAccessState").GetString());
        Assert.Equal(agora.AddDays(-2), r.GetProperty("lastAccessAt").GetDateTimeOffset());
        Assert.False(r.TryGetProperty("availableActions", out _));

        JsonElement p = itens[provisoria];
        Assert.Equal("blocked", p.GetProperty("status").GetString());
        Assert.Equal(agora.AddMinutes(7), p.GetProperty("temporaryBlockUntil").GetDateTimeOffset());
        Assert.Equal("provisional", p.GetProperty("passwordStatus").GetString());
        Assert.Equal("never", p.GetProperty("lastAccessState").GetString());
        Assert.False(p.TryGetProperty("lastAccessAt", out _));

        Assert.Equal("provisionalExpired", itens[vencida].GetProperty("passwordStatus").GetString());
        Assert.Equal("unknown", itens[vencida].GetProperty("lastAccessState").GetString());
        Assert.True(itens[suporte].GetProperty("isSupport").GetBoolean());
        Assert.Equal("Administrador", itens[suporte].GetProperty("profile").GetProperty("name").GetString());
    }

    [Fact]
    public async Task Detalhe_ComMotivosPrazoPrimeiroAcessoAlteracaoEAcoes()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        DateTimeOffset agora = Relogio.GetUtcNow();
        Guid nova = await CriarAlvoAsync(nome: "Conta Nova", primeiroAcessoConcluido: false);
        Guid bloqueada = await CriarAlvoAsync(nome: "Conta Bloqueada", ajuste: u => u.Bloquear(agora, MotivoSituacaoConta.SuspeitaUsoIndevido));
        Guid desativada = await CriarAlvoAsync(nome: "Conta Desativada", ajuste: u => u.Desativar(agora, MotivoSituacaoConta.Desligamento));

        // Act
        JsonElement detalheNova = await DetalheAsync(await cliente.EnviarAsync(HttpMethod.Get, RotaConta(nova)));
        JsonElement detalheBloqueada = await DetalheAsync(await cliente.EnviarAsync(HttpMethod.Get, RotaConta(bloqueada)));
        JsonElement detalheDesativada = await DetalheAsync(await cliente.EnviarAsync(HttpMethod.Get, RotaConta(desativada)));

        // Assert
        Assert.Equal(nova, detalheNova.GetProperty("id").GetGuid());
        Assert.False(detalheNova.GetProperty("firstAccessCompleted").GetBoolean());
        Assert.False(detalheNova.GetProperty("administrativeBlock").GetBoolean());
        Assert.Equal(agora.Add(RegrasSenhaProvisoria.Validade), detalheNova.GetProperty("provisionalPasswordExpiresAt").GetDateTimeOffset());
        Assert.Equal(agora, detalheNova.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal(
            ["correctData", "changeProfile", "block", "deactivate", "resetPassword", "endSessions"],
            Acoes(detalheNova));

        Assert.True(detalheBloqueada.GetProperty("administrativeBlock").GetBoolean());
        Assert.Equal("suspectedMisuse", detalheBloqueada.GetProperty("blockReason").GetString());
        Assert.False(detalheBloqueada.TryGetProperty("provisionalPasswordExpiresAt", out _));
        Assert.Equal(["changeProfile", "unblock", "deactivate", "resetPassword", "endSessions"], Acoes(detalheBloqueada));

        Assert.Equal("deactivated", detalheDesativada.GetProperty("status").GetString());
        Assert.Equal("dismissal", detalheDesativada.GetProperty("deactivationReason").GetString());
        Assert.False(detalheDesativada.TryGetProperty("blockReason", out _));
        Assert.Equal(["reactivate"], Acoes(detalheDesativada));
    }

    [Fact]
    public async Task Detalhe_SoLeituraOuPropriaConta_SemAcoes()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A, ComPerfilGestor());
        (Guid idAdministrador, ClienteAcessoHttp administrador) = await EntrarComPerfilAsync(api);
        (_, ClienteAcessoHttp auditor) = await EntrarComPerfilAsync(api, PerfilAuditor);
        Guid alvo = await CriarAlvoAsync();

        // Act
        JsonElement propria = await DetalheAsync(await administrador.EnviarAsync(HttpMethod.Get, RotaConta(idAdministrador)));
        JsonElement soLeitura = await DetalheAsync(await auditor.EnviarAsync(HttpMethod.Get, RotaConta(alvo)));
        JsonElement outra = await DetalheAsync(await administrador.EnviarAsync(HttpMethod.Get, RotaConta(alvo)));

        // Assert
        Assert.Empty(Acoes(propria));
        Assert.Empty(Acoes(soLeitura));
        Assert.NotEmpty(Acoes(outra));
    }

    [Fact]
    public async Task Detalhe_Inexistente_404ContaNaoEncontrada()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Get, RotaConta(Guid.CreateVersion7()));

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.NotFound, "CONTA_NAO_ENCONTRADA");
    }

    [Fact]
    public async Task Parametros_ForaDoContrato_400PorCampo()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Get, $"{RotaContas}?status=bloqueada&pageSize=500");

        // Assert
        JsonElement problema = await AssegurarProblemaAsync(resposta, HttpStatusCode.BadRequest, "INPUT_INVALID");
        Assert.True(problema.GetProperty("errors").TryGetProperty("status", out _));
        Assert.True(problema.GetProperty("errors").TryGetProperty("pageSize", out _));
    }

    private static string Marca() => $"m{Guid.NewGuid():N}"[..13];

    private static async Task<JsonElement> ListarAsync(ClienteAcessoHttp cliente, string consulta)
    {
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Get, $"{RotaContas}?{consulta}");
        return await AssegurarSucessoAsync(resposta);
    }

    private static Guid[] Ids(JsonElement pagina) =>
        [.. pagina.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid())];

    private static (int Pagina, int Tamanho, int Total, int Paginas) Totais(JsonElement pagina) =>
        (pagina.GetProperty("page").GetInt32(),
            pagina.GetProperty("pageSize").GetInt32(),
            pagina.GetProperty("totalItems").GetInt32(),
            pagina.GetProperty("totalPages").GetInt32());
}

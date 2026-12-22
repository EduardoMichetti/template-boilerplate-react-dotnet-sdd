namespace Platform.IntegrationTests.Accounts;

using System.Net;
using System.Text.Json;
using Platform.Domain.Access;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Xunit;

/// <summary>
/// Criação, correção e os
/// sete comandos, cada sucesso com o <c>AccountDetail</c> e exatamente um registro no histórico; recusas sem
/// registro.
/// </summary>
public sealed class TestesAcoesConta(FixtureInstalacaoPostgres fixture)
    : TesteContasBase(fixture), IClassFixture<FixtureInstalacaoPostgres>
{
    [Fact]
    public async Task Criar_201ComDetalheProvisoriaERegistro()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string email = ContasSinteticas.NovoEmail("nova");
        DateTimeOffset agora = Relogio.GetUtcNow();

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Post, RotaContas, Corpo(new
        {
            displayName = "  Pessoa Nova  ",
            email = $"  {email}  ",
            profile = CodigosPerfil.Usuario,
            password = SenhaProvisoria,
        }));

        // Assert
        JsonElement detalhe = await DetalheAsync(resposta, HttpStatusCode.Created);
        Guid id = detalhe.GetProperty("id").GetGuid();
        Assert.Equal("Pessoa Nova", detalhe.GetProperty("displayName").GetString());
        Assert.Equal(email, detalhe.GetProperty("email").GetString());
        Assert.Equal(CodigosPerfil.Usuario, detalhe.GetProperty("profile").GetProperty("code").GetString());
        Assert.Equal("active", detalhe.GetProperty("status").GetString());
        Assert.Equal("provisional", detalhe.GetProperty("passwordStatus").GetString());
        Assert.False(detalhe.GetProperty("firstAccessCompleted").GetBoolean());
        Assert.False(detalhe.GetProperty("isSupport").GetBoolean());
        Assert.Equal("never", detalhe.GetProperty("lastAccessState").GetString());
        Assert.Equal(agora.Add(RegrasSenhaProvisoria.Validade), detalhe.GetProperty("provisionalPasswordExpiresAt").GetDateTimeOffset());
        RegistroOperacaoAcesso registro = UmRegistro(await RegistrosAsync(id), TipoOperacaoAcesso.CriarConta, autor);
        Assert.Null(registro.CodigoPerfilAnterior);
        Assert.Equal(CodigosPerfil.Usuario, registro.CodigoPerfilNovo);
        using HttpResponseMessage login = await CriarCliente(api).LoginAsync(email, SenhaProvisoria);
        Assert.Equal(HttpStatusCode.Created, login.StatusCode);
    }

    [Fact]
    public async Task Criar_EmailDeContaDesativadaEmOutraCaixa_409SemRegistro()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string email = ContasSinteticas.NovoEmail("existente");
        Guid existente = await CriarAlvoAsync(email: email, ajuste: u => u.Desativar(Relogio.GetUtcNow(), null));

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Post, RotaContas, Criacao(email.ToUpperInvariant()));

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.Conflict, "CONTA_EMAIL_JA_CADASTRADO");
        Assert.Empty(await RegistrosAsync(existente));
    }

    [Fact]
    public async Task Criar_Simultaneas_Uma201EUma409NuncaErro500()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp primeiro) = await EntrarComPerfilAsync(api);
        (_, ClienteAcessoHttp segundo) = await EntrarComPerfilAsync(api);

        for (int rodada = 0; rodada < 5; rodada++)
        {
            string email = ContasSinteticas.NovoEmail("simultanea");

            // Act
            HttpResponseMessage[] respostas = await Task.WhenAll(
                primeiro.EnviarAsync(HttpMethod.Post, RotaContas, Criacao(email)),
                segundo.EnviarAsync(HttpMethod.Post, RotaContas, Criacao(email)));

            // Assert
            Assert.Equal(
                [HttpStatusCode.Created, HttpStatusCode.Conflict],
                respostas.Select(r => r.StatusCode).Order());
            await AssegurarProblemaAsync(respostas.Single(r => r.StatusCode == HttpStatusCode.Conflict), HttpStatusCode.Conflict, "CONTA_EMAIL_JA_CADASTRADO");
            foreach (HttpResponseMessage resposta in respostas)
            {
                resposta.Dispose();
            }
        }
    }

    [Fact]
    public async Task Criar_SenhaForaDaPolitica_400SemEcoar()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        const string SenhaFraca = "SoLetrasSemNumero";

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(
            HttpMethod.Post, RotaContas, Criacao(ContasSinteticas.NovoEmail("fraca"), SenhaFraca));

        // Assert
        JsonElement problema = await AssegurarProblemaAsync(resposta, HttpStatusCode.BadRequest, "INPUT_INVALID");
        Assert.True(problema.GetProperty("errors").TryGetProperty("password", out _));
        Assert.DoesNotContain(SenhaFraca, problema.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Corrigir_AntesDoPrimeiroAcesso_200EPessoaEntraComOEmailNovo()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string emailAntigo = ContasSinteticas.NovoEmail("antigo");
        string emailNovo = ContasSinteticas.NovoEmail("novo");
        Guid alvo = await CriarAlvoAsync(email: emailAntigo, nome: "Nome Errado", primeiroAcessoConcluido: false);
        string? carimboAntes = (await ContasSinteticas.ContaAsync(A, alvo)).SecurityStamp;

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(
            HttpMethod.Patch, RotaConta(alvo), Corpo(new { displayName = "Nome Certo", email = emailNovo }));

        // Assert
        JsonElement detalhe = await DetalheAsync(resposta);
        Assert.Equal("Nome Certo", detalhe.GetProperty("displayName").GetString());
        Assert.Equal(emailNovo, detalhe.GetProperty("email").GetString());
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, alvo);
        Assert.Equal(emailNovo.ToUpperInvariant(), conta.NormalizedEmail);
        Assert.Equal(emailNovo, conta.UserName);
        Assert.Equal(emailNovo.ToUpperInvariant(), conta.NormalizedUserName);
        Assert.NotEqual(carimboAntes, conta.SecurityStamp);
        RegistroOperacaoAcesso registro = UmRegistro(await RegistrosAsync(alvo), TipoOperacaoAcesso.CorrigirDadosConta, autor);
        Assert.Equal(("Nome Errado", "Nome Certo"), (registro.NomeAnterior, registro.NomeNovo));
        Assert.Equal((emailAntigo, emailNovo), (registro.EmailAnterior, registro.EmailNovo));
        using HttpResponseMessage comNovo = await CriarCliente(api).LoginAsync(emailNovo, ContasSinteticas.SenhaPadraoA);
        using HttpResponseMessage comAntigo = await CriarCliente(api).LoginAsync(emailAntigo, ContasSinteticas.SenhaPadraoA);
        Assert.Equal(HttpStatusCode.Created, comNovo.StatusCode);
        await AssegurarProblemaAsync(comAntigo, HttpStatusCode.Unauthorized, "AUTH_INVALID");
    }

    [Fact]
    public async Task Corrigir_SoONome_RegistroSemEmail()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync(nome: "Antes", primeiroAcessoConcluido: false);
        string? carimboAntes = (await ContasSinteticas.ContaAsync(A, alvo)).SecurityStamp;

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Patch, RotaConta(alvo), """{"displayName":"Depois"}""");

        // Assert
        Assert.Equal("Depois", (await DetalheAsync(resposta)).GetProperty("displayName").GetString());
        RegistroOperacaoAcesso registro = UmRegistro(await RegistrosAsync(alvo), TipoOperacaoAcesso.CorrigirDadosConta, autor);
        Assert.Equal(("Antes", "Depois"), (registro.NomeAnterior, registro.NomeNovo));
        Assert.Null(registro.EmailAnterior);
        Assert.Null(registro.EmailNovo);
        Assert.Equal(carimboAntes, (await ContasSinteticas.ContaAsync(A, alvo)).SecurityStamp);
    }

    [Fact]
    public async Task Corrigir_EmailDeOutraConta_409SemRegistro()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string emailOcupado = ContasSinteticas.NovoEmail("ocupado");
        await CriarAlvoAsync(email: emailOcupado);
        Guid alvo = await CriarAlvoAsync(primeiroAcessoConcluido: false);

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(
            HttpMethod.Patch, RotaConta(alvo), Corpo(new { email = emailOcupado.ToUpperInvariant() }));

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.Conflict, "CONTA_EMAIL_JA_CADASTRADO");
        Assert.Empty(await RegistrosAsync(alvo));
    }

    [Fact]
    public async Task Corrigir_DepoisDoPrimeiroAcesso_409PrimeiroAcessoConcluido()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync(nome: "Mantido");

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Patch, RotaConta(alvo), """{"displayName":"Outro"}""");

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.Conflict, "CONTA_PRIMEIRO_ACESSO_CONCLUIDO");
        Assert.Equal("Mantido", (await ContasSinteticas.ContaAsync(A, alvo)).NomeExibicao);
        Assert.Empty(await RegistrosAsync(alvo));
    }

    [Fact]
    public async Task TrocarPerfil_200EncerraSessoesDaContaAlvo()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        (Guid alvo, ClienteAcessoHttp sessaoAlvo) = await AlvoComSessaoAsync(api);

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, "change-profile", """{"profile":"administrador"}""");

        // Assert
        JsonElement detalhe = await DetalheAsync(resposta);
        Assert.Equal(CodigosPerfil.Administrador, detalhe.GetProperty("profile").GetProperty("code").GetString());
        RegistroOperacaoAcesso registro = UmRegistro(await RegistrosAsync(alvo), TipoOperacaoAcesso.TrocarPerfil, autor);
        Assert.Equal((CodigosPerfil.Usuario, CodigosPerfil.Administrador), (registro.CodigoPerfilAnterior, registro.CodigoPerfilNovo));
        await AssegurarSessaoEncerradaAsync(sessaoAlvo, alvo);
    }

    [Fact]
    public async Task Bloquear_MotivoObrigatorio_EncerraSessoesERegistraMotivo()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        (Guid alvo, ClienteAcessoHttp sessaoAlvo) = await AlvoComSessaoAsync(api);

        // Act
        using HttpResponseMessage semMotivo = await ComandoAsync(cliente, alvo, "block", "{}");
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, "block", """{"reason":"leave"}""");

        // Assert
        await AssegurarProblemaAsync(semMotivo, HttpStatusCode.BadRequest, "INPUT_INVALID");
        JsonElement detalhe = await DetalheAsync(resposta);
        Assert.Equal("blocked", detalhe.GetProperty("status").GetString());
        Assert.True(detalhe.GetProperty("administrativeBlock").GetBoolean());
        Assert.Equal("leave", detalhe.GetProperty("blockReason").GetString());
        RegistroOperacaoAcesso registro = UmRegistro(await RegistrosAsync(alvo), TipoOperacaoAcesso.BloquearConta, autor);
        Assert.Equal(MotivoSituacaoConta.Afastamento, registro.MotivoSituacao);
        await AssegurarSessaoEncerradaAsync(sessaoAlvo, alvo);
    }

    [Fact]
    public async Task Desbloquear_LimpaOsDoisBloqueiosSemRestaurarSessoes()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        (Guid alvo, ClienteAcessoHttp sessaoAlvo) = await AlvoComSessaoAsync(api);
        using HttpResponseMessage bloqueio = await ComandoAsync(cliente, alvo, "block", """{"reason":"other"}""");
        await ContasSinteticas.AlterarContaAsync(A, Relogio, alvo, u =>
        {
            u.LockoutEnd = Relogio.GetUtcNow().AddMinutes(10);
            u.AccessFailedCount = 3;
        });

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, "unblock");

        // Assert
        JsonElement detalhe = await DetalheAsync(resposta);
        Assert.Equal("active", detalhe.GetProperty("status").GetString());
        Assert.False(detalhe.GetProperty("administrativeBlock").GetBoolean());
        Assert.False(detalhe.TryGetProperty("blockReason", out _));
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, alvo);
        Assert.Null(conta.LockoutEnd);
        Assert.Equal(0, conta.AccessFailedCount);
        Assert.Single(await RegistrosAsync(alvo), r => r.TipoOperacao == TipoOperacaoAcesso.DesbloquearConta && r.IdUsuarioAutor == autor);
        using HttpResponseMessage me = await sessaoAlvo.MeAsync();
        await AssegurarProblemaAsync(me, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
    }

    [Fact]
    public async Task Desbloquear_ContaDesativada_409SemReativar()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync(ajuste: u =>
        {
            u.Bloquear(Relogio.GetUtcNow(), MotivoSituacaoConta.Outro);
            u.Desativar(Relogio.GetUtcNow(), MotivoSituacaoConta.Outro);
        });

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, "unblock");

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.Conflict, "CONTA_DESATIVADA");
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, alvo);
        Assert.False(conta.EstaAtivo);
        Assert.NotNull(conta.BloqueadaEm);
    }

    [Fact]
    public async Task Desativar_MotivoObrigatorio_EncerraSessoes()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        (Guid alvo, ClienteAcessoHttp sessaoAlvo) = await AlvoComSessaoAsync(api);

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, "deactivate", """{"reason":"dismissal"}""");

        // Assert
        JsonElement detalhe = await DetalheAsync(resposta);
        Assert.Equal("deactivated", detalhe.GetProperty("status").GetString());
        Assert.Equal("dismissal", detalhe.GetProperty("deactivationReason").GetString());
        Assert.Equal(["reactivate"], Acoes(detalhe));
        RegistroOperacaoAcesso registro = UmRegistro(await RegistrosAsync(alvo), TipoOperacaoAcesso.DesativarConta, autor);
        Assert.Equal(MotivoSituacaoConta.Desligamento, registro.MotivoSituacao);
        await AssegurarSessaoEncerradaAsync(sessaoAlvo, alvo);
    }

    [Fact]
    public async Task Reativar_SenhaProvisoriaNova_AnteriorNaoEntra()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string email = ContasSinteticas.NovoEmail("reativada");
        Guid alvo = await CriarAlvoAsync(email: email, ajuste: u => u.Desativar(Relogio.GetUtcNow(), MotivoSituacaoConta.Afastamento));

        // Act
        using HttpResponseMessage semSenha = await ComandoAsync(cliente, alvo, "reactivate", "{}");
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, "reactivate", Corpo(new { password = OutraSenha }));

        // Assert
        await AssegurarProblemaAsync(semSenha, HttpStatusCode.BadRequest, "INPUT_INVALID");
        JsonElement detalhe = await DetalheAsync(resposta);
        Assert.Equal("active", detalhe.GetProperty("status").GetString());
        Assert.Equal("provisional", detalhe.GetProperty("passwordStatus").GetString());
        Assert.False(detalhe.TryGetProperty("deactivationReason", out _));
        UmRegistro(await RegistrosAsync(alvo), TipoOperacaoAcesso.ReativarConta, autor);
        using HttpResponseMessage comAnterior = await CriarCliente(api).LoginAsync(email, ContasSinteticas.SenhaPadraoA);
        using HttpResponseMessage comNova = await CriarCliente(api).LoginAsync(email, OutraSenha);
        await AssegurarProblemaAsync(comAnterior, HttpStatusCode.Unauthorized, "AUTH_INVALID");
        Assert.Equal(HttpStatusCode.Created, comNova.StatusCode);
    }

    [Fact]
    public async Task Reativar_MantemOBloqueioAdministrativo()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync(ajuste: u =>
        {
            u.Bloquear(Relogio.GetUtcNow(), MotivoSituacaoConta.SuspeitaUsoIndevido);
            u.Desativar(Relogio.GetUtcNow(), MotivoSituacaoConta.Outro);
        });

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, "reactivate", Corpo(new { password = OutraSenha }));

        // Assert
        JsonElement detalhe = await DetalheAsync(resposta);
        Assert.Equal("blocked", detalhe.GetProperty("status").GetString());
        Assert.True(detalhe.GetProperty("administrativeBlock").GetBoolean());
        Assert.Equal("suspectedMisuse", detalhe.GetProperty("blockReason").GetString());
    }

    [Fact]
    public async Task RedefinirSenha_EncerraSessoesSemReabrirCorrecao()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        (Guid alvo, ClienteAcessoHttp sessaoAlvo) = await AlvoComSessaoAsync(api);
        await ContasSinteticas.AlterarContaAsync(A, Relogio, alvo, u => u.LockoutEnd = Relogio.GetUtcNow().AddMinutes(5));

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, "reset-password", Corpo(new { password = OutraSenha }));

        // Assert
        JsonElement detalhe = await DetalheAsync(resposta);
        Assert.Equal("provisional", detalhe.GetProperty("passwordStatus").GetString());
        Assert.Equal("active", detalhe.GetProperty("status").GetString());
        Assert.True(detalhe.GetProperty("firstAccessCompleted").GetBoolean());
        Assert.DoesNotContain("correctData", Acoes(detalhe));
        UmRegistro(await RegistrosAsync(alvo), TipoOperacaoAcesso.RedefinirSenha, autor);
        await AssegurarSessaoEncerradaAsync(sessaoAlvo, alvo);
    }

    [Fact]
    public async Task EncerrarSessoes_RevogaTodasAsSessoesVigentes()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        string email = ContasSinteticas.NovoEmail("sessoes");
        Guid alvo = await CriarAlvoAsync(email: email);
        ClienteAcessoHttp primeira = CriarCliente(api);
        ClienteAcessoHttp segunda = CriarCliente(api);
        await primeira.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        await segunda.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, "end-sessions");

        // Assert
        Assert.Equal(alvo, (await DetalheAsync(resposta)).GetProperty("id").GetGuid());
        UmRegistro(await RegistrosAsync(alvo), TipoOperacaoAcesso.RevogarSessoes, autor);
        await AssegurarSessaoEncerradaAsync(primeira, alvo);
        using HttpResponseMessage me = await segunda.MeAsync();
        await AssegurarProblemaAsync(me, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
    }

    [Fact]
    public async Task AcaoRepetida_409SituacaoJaAplicadaSemSegundoRegistro()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync();
        using HttpResponseMessage primeira = await ComandoAsync(cliente, alvo, "block", """{"reason":"leave"}""");

        // Act
        using HttpResponseMessage repetida = await ComandoAsync(cliente, alvo, "block", """{"reason":"other"}""");
        using HttpResponseMessage mesmoPerfil = await ComandoAsync(cliente, alvo, "change-profile", """{"profile":"usuario"}""");

        // Assert
        Assert.Equal(HttpStatusCode.OK, primeira.StatusCode);
        await AssegurarProblemaAsync(repetida, HttpStatusCode.Conflict, "CONTA_SITUACAO_JA_APLICADA");
        await AssegurarProblemaAsync(mesmoPerfil, HttpStatusCode.Conflict, "CONTA_SITUACAO_JA_APLICADA");
        Assert.Single(await RegistrosAsync(alvo));
    }

    [Theory]
    [InlineData("change-profile", """{"profile":"administrador"}""")]
    [InlineData("block", """{"reason":"leave"}""")]
    [InlineData("deactivate", """{"reason":"leave"}""")]
    [InlineData("reset-password", """{"password":"Redefinida#2026b"}""")]
    [InlineData("end-sessions", null)]
    public async Task AcaoSobreDesativada_409ContaDesativada(string comando, string? corpo)
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync(ajuste: u => u.Desativar(Relogio.GetUtcNow(), null));

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, comando, corpo);

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.Conflict, "CONTA_DESATIVADA");
        Assert.Empty(await RegistrosAsync(alvo));
    }

    [Fact]
    public async Task ConflitoNaGravacao_409AlteracaoConcorrenteSemRegistro()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync();
        api.Falhas.ConflitarProximasGravacoesUsuario(1);

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, "block", """{"reason":"leave"}""");

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.Conflict, "CONTA_ALTERACAO_CONCORRENTE");
        Assert.Null((await ContasSinteticas.ContaAsync(A, alvo)).BloqueadaEm);
        Assert.Empty(await RegistrosAsync(alvo));
    }

    [Theory]
    [InlineData("PATCH", "", """{"displayName":"Eu"}""")]
    [InlineData("POST", "/change-profile", """{"profile":"usuario"}""")]
    [InlineData("POST", "/block", """{"reason":"leave"}""")]
    [InlineData("POST", "/deactivate", """{"reason":"leave"}""")]
    [InlineData("POST", "/reset-password", """{"password":"Redefinida#2026b"}""")]
    [InlineData("POST", "/end-sessions", null)]
    public async Task PropriaConta_422PropriaAcaoVedada(string metodo, string sufixo, string? corpo)
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (Guid autor, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(new HttpMethod(metodo), RotaConta(autor) + sufixo, corpo);

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.UnprocessableEntity, "CONTA_PROPRIA_ACAO_VEDADA");
        Assert.Empty(await RegistrosAsync(autor));
    }

    [Theory]
    [InlineData("PATCH", "", """{"displayName":"Outro"}""")]
    [InlineData("POST", "/change-profile", """{"profile":"usuario"}""")]
    [InlineData("POST", "/reset-password", """{"password":"Redefinida#2026b"}""")]
    [InlineData("POST", "/end-sessions", null)]
    [InlineData("POST", "/reactivate", """{"password":"Redefinida#2026b"}""")]
    public async Task Suporte_422SuporteProtegida(string metodo, string sufixo, string? corpo)
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid suporte = await CriarAlvoAsync(perfil: CodigosPerfil.Administrador, suporte: true, primeiroAcessoConcluido: false);

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(new HttpMethod(metodo), RotaConta(suporte) + sufixo, corpo);

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.UnprocessableEntity, "CONTA_SUPORTE_PROTEGIDA");
        Assert.Empty(await RegistrosAsync(suporte));
    }

    [Fact]
    public async Task Suporte_BloquearEDesbloquearPassam()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid suporte = await CriarAlvoAsync(perfil: CodigosPerfil.Administrador, suporte: true);

        // Act
        using HttpResponseMessage bloqueio = await ComandoAsync(cliente, suporte, "block", """{"reason":"suspectedMisuse"}""");
        using HttpResponseMessage desbloqueio = await ComandoAsync(cliente, suporte, "unblock");

        // Assert
        Assert.Equal(["unblock", "deactivate"], Acoes(await DetalheAsync(bloqueio)));
        Assert.Equal("active", (await DetalheAsync(desbloqueio)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Escalada_422EscaladaVedada()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A, ComPerfilGestor());
        (_, ClienteAcessoHttp gestor) = await EntrarComPerfilAsync(api, PerfilGestor);
        Guid administrador = await CriarAlvoAsync(perfil: CodigosPerfil.Administrador);
        Guid usuario = await CriarAlvoAsync();

        // Act
        using HttpResponseMessage sobreAdministrador = await ComandoAsync(gestor, administrador, "block", """{"reason":"leave"}""");
        using HttpResponseMessage paraAdministrador = await ComandoAsync(gestor, usuario, "change-profile", """{"profile":"administrador"}""");
        using HttpResponseMessage criarAdministrador = await gestor.EnviarAsync(
            HttpMethod.Post, RotaContas, Criacao(ContasSinteticas.NovoEmail("escalada"), perfil: CodigosPerfil.Administrador));
        using HttpResponseMessage permitida = await ComandoAsync(gestor, usuario, "change-profile", Corpo(new { profile = PerfilGestor }));

        // Assert
        await AssegurarProblemaAsync(sobreAdministrador, HttpStatusCode.UnprocessableEntity, "CONTA_ESCALADA_VEDADA");
        await AssegurarProblemaAsync(paraAdministrador, HttpStatusCode.UnprocessableEntity, "CONTA_ESCALADA_VEDADA");
        await AssegurarProblemaAsync(criarAdministrador, HttpStatusCode.UnprocessableEntity, "CONTA_ESCALADA_VEDADA");
        Assert.Equal(PerfilGestor, (await DetalheAsync(permitida)).GetProperty("profile").GetProperty("code").GetString());
        Assert.Empty(await RegistrosAsync(administrador));
    }

    [Fact]
    public async Task PerfilForaDoCatalogo_422PerfilDesconhecido()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync();

        // Act
        using HttpResponseMessage troca = await ComandoAsync(cliente, alvo, "change-profile", """{"profile":"perfil-removido"}""");
        using HttpResponseMessage criacao = await cliente.EnviarAsync(
            HttpMethod.Post, RotaContas, Criacao(ContasSinteticas.NovoEmail("desconhecido"), perfil: "perfil-removido"));

        // Assert
        await AssegurarProblemaAsync(troca, HttpStatusCode.UnprocessableEntity, "CONTA_PERFIL_DESCONHECIDO");
        await AssegurarProblemaAsync(criacao, HttpStatusCode.UnprocessableEntity, "CONTA_PERFIL_DESCONHECIDO");
        Assert.Empty(await RegistrosAsync(alvo));
    }

    [Fact]
    public async Task FalhaAoGravar_RollbackE503SemRegistro()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        (Guid alvo, ClienteAcessoHttp sessaoAlvo) = await AlvoComSessaoAsync(api);
        api.Falhas.FalharProximosCommits(1);

        // Act
        using HttpResponseMessage resposta = await ComandoAsync(cliente, alvo, "block", """{"reason":"leave"}""");

        // Assert
        await AssegurarProblemaAsync(resposta, HttpStatusCode.ServiceUnavailable, "DEPENDENCY_UNAVAILABLE");
        Assert.Null((await ContasSinteticas.ContaAsync(A, alvo)).BloqueadaEm);
        Assert.Empty(await RegistrosAsync(alvo));
        using HttpResponseMessage me = await sessaoAlvo.MeAsync();
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task SemExclusaoDefinitiva()
    {
        // Arrange
        FabricaApiInstalacao api = CriarApi(A);
        (_, ClienteAcessoHttp cliente) = await EntrarComPerfilAsync(api);
        Guid alvo = await CriarAlvoAsync();

        // Act
        using HttpResponseMessage resposta = await cliente.EnviarAsync(HttpMethod.Delete, RotaConta(alvo));

        // Assert
        Assert.False(resposta.IsSuccessStatusCode);
        Assert.True((await ContasSinteticas.ContaAsync(A, alvo)).EstaAtivo);
    }

    private static string Corpo(object valor) => JsonSerializer.Serialize(valor);

    private static string Criacao(string email, string senha = SenhaProvisoria, string perfil = CodigosPerfil.Usuario) =>
        Corpo(new { displayName = "Pessoa Nova", email, profile = perfil, password = senha });

    private static RegistroOperacaoAcesso UmRegistro(List<RegistroOperacaoAcesso> registros, TipoOperacaoAcesso tipo, Guid autor)
    {
        RegistroOperacaoAcesso registro = Assert.Single(registros);
        Assert.Equal(tipo, registro.TipoOperacao);
        Assert.Equal(PapelExecutorOperacao.Usuario, registro.PapelExecutor);
        Assert.Equal(ResultadoOperacaoAcesso.Sucesso, registro.Resultado);
        Assert.Equal(autor, registro.IdUsuarioAutor);
        Assert.Null(registro.LoginOperador);
        return registro;
    }

    private async Task<(Guid Id, ClienteAcessoHttp Sessao)> AlvoComSessaoAsync(FabricaApiInstalacao api)
    {
        string email = ContasSinteticas.NovoEmail("comsessao");
        Guid alvo = await CriarAlvoAsync(email: email);
        ClienteAcessoHttp sessao = CriarCliente(api);
        await sessao.EntrarAsync(email, ContasSinteticas.SenhaPadraoA);
        return (alvo, sessao);
    }

    private async Task AssegurarSessaoEncerradaAsync(ClienteAcessoHttp sessao, Guid alvo)
    {
        using HttpResponseMessage me = await sessao.MeAsync();
        await AssegurarProblemaAsync(me, HttpStatusCode.Unauthorized, "AUTH_REQUIRED");
        Assert.All(await ContasSinteticas.SessoesAsync(A, alvo), s => Assert.NotNull(s.RevogadaEm));
    }
}

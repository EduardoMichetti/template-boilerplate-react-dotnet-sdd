namespace Platform.IntegrationTests.Operations;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application.Access.Operations;
using Platform.Application.Auditing;
using Platform.Domain.Access;
using Platform.Domain.Auditing;
using Platform.Domain.Identifiers;
using Platform.Infrastructure.Access;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Platform.IntegrationTests.Support;
using Platform.Tests.Common;
using Xunit;

/// <summary>
/// casos de uso de conta do host operacional com perfil obrigatório e
/// senha provisória. Os casos de concessão individual saíram com a tabela de concessões; perfis,
/// suporte, último administrador e desbloqueio ficam em <see cref="TestesOperacoesPerfis"/>.
/// </summary>
public sealed class TestesOperacoesConta(FixtureInstalacaoPostgres fixture)
    : IClassFixture<FixtureInstalacaoPostgres>, IAsyncLifetime
{
    private readonly RelogioControlavel _relogio = new(new DateTimeOffset(2026, 11, 8, 12, 0, 0, TimeSpan.Zero));

    public async ValueTask InitializeAsync()
    {
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        foreach (InstalacaoTestePostgres tenant in new[] { fixture.TenantA, fixture.TenantB })
        {
            await BancoTeste.MigrarAsync(tenant, _relogio, cancelamento);
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CriarConta_ComPerfil_GravaSenhaProvisoriaPrimeiroAcessoPendenteEAuditoria()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres tenant = fixture.TenantA;
        string email = ContasSinteticas.NovoEmail("novo");
        const string Nome = "Usuário Novo";
        const string SenhaValida = "SenhaValida123!";
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio, SenhaValida);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoCriarConta>()
            .ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, email, Nome, CodigosPerfil.Usuario, false, cancelamento);

        // Assert
        Assert.True(resultado.Sucesso, $"Criar falhou: {resultado.Codigo} - {resultado.MensagemDiagnostico}");
        Assert.Equal("SUCESSO", resultado.Codigo);
        Assert.Equal(TipoOperacaoAcesso.CriarConta, resultado.Operacao);
        Assert.Equal(tenant.LoginOperadorUm, resultado.LoginOperador);
        Assert.Equal(7, resultado.IdUsuario!.Value.Version);

        UsuarioAplicacao usuario = await ContasSinteticas.ContaAsync(tenant, resultado.IdUsuario.Value);
        Assert.Equal(email, usuario.Email);
        Assert.Equal(Nome, usuario.NomeExibicao);
        Assert.Equal(CodigosPerfil.Usuario, usuario.CodigoPerfil);
        Assert.Equal(PreferenciaTema.Sistema, usuario.PreferenciaTema);
        Assert.False(usuario.ContaSuporte);
        Assert.False(usuario.PrimeiroAcessoConcluido);
        Assert.Equal(_relogio.GetUtcNow().Add(RegrasSenhaProvisoria.Validade), usuario.SenhaProvisoriaAte);
        Assert.Null(usuario.UltimoAcessoEm);
        Assert.True(usuario.EstaAtivo);

        // Autoria vem do login verificado na conexão, não da fixture
        Assert.Equal(TipoAutor.Operador, usuario.TipoAutorCriacao);
        Assert.Equal(tenant.LoginOperadorUm, usuario.AutorCriacao);
        Assert.Equal(resultado.IdOperacao, usuario.IdOperacaoCriacao);

        RegistroOperacaoAcesso registro = await LerRegistroAsync(tenant, resultado.IdOperacao, cancelamento);
        Assert.Equal(ResultadoOperacaoAcesso.Sucesso, registro.Resultado);
        Assert.Equal(PapelExecutorOperacao.Operador, registro.PapelExecutor);
        Assert.Equal(tenant.LoginOperadorUm, registro.LoginOperador);
        Assert.Null(registro.IdUsuarioAutor);
        Assert.Equal(resultado.IdUsuario, registro.IdUsuarioAlvo);
        Assert.Null(registro.CodigoPerfilAnterior);
        Assert.Equal(CodigosPerfil.Usuario, registro.CodigoPerfilNovo);
    }

    [Theory]
    [InlineData("curta")]
    [InlineData("semnumerooumaiuscula!")]
    [InlineData("SEMNUMEROMINUSCULA!")]
    [InlineData("SemNaoAlfanumerico123")]
    public async Task CriarConta_ComSenhaForaDaPolitica_FalhaAntesDePersistir(string senhaInvalida)
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres tenant = fixture.TenantA;
        string email = ContasSinteticas.NovoEmail("senha-fraca");
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio, senhaInvalida);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoCriarConta>()
            .ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, email, "Nome", CodigosPerfil.Usuario, false, cancelamento);

        // Assert
        Assert.False(resultado.Sucesso);
        Assert.Equal("SENHA_FORA_DA_POLITICA", resultado.Codigo);
        Assert.False(await escopo.Contexto.Users.AnyAsync(u => u.Email == email, cancelamento));
        RegistroOperacaoAcesso registro = await LerRegistroAsync(tenant, resultado.IdOperacao, cancelamento);
        Assert.Equal(ResultadoOperacaoAcesso.Falha, registro.Resultado);
        Assert.Equal("SENHA_FORA_DA_POLITICA", registro.CodigoResultado);
    }

    [Fact]
    public async Task DesativarConta_SemMotivo_RevogaSessoesAtualizaStampERegistraMotivoNulo()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres tenant = fixture.TenantA;
        (Guid idUsuario, string stampOriginal) = await CriarUsuarioESessaoAsync(tenant, cancelamento);
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorDois, tenant.LoginOperadorDois, _relogio);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoDesativarConta>()
            .ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, idUsuario, null, cancelamento);

        // Assert
        Assert.True(resultado.Sucesso, $"Desativar falhou: {resultado.Codigo} - {resultado.MensagemDiagnostico}");
        Assert.Equal(tenant.LoginOperadorDois, resultado.LoginOperador);

        UsuarioAplicacao usuario = await ContasSinteticas.ContaAsync(tenant, idUsuario);
        Assert.False(usuario.EstaAtivo);
        Assert.Equal(_relogio.GetUtcNow(), usuario.DesativadaEm);
        Assert.Null(usuario.MotivoDesativacao);
        Assert.NotEqual(stampOriginal, usuario.SecurityStamp);
        Assert.Equal(TipoAutor.Operador, usuario.TipoAutorAlteracao);
        Assert.Equal(tenant.LoginOperadorDois, usuario.AutorAlteracao);
        Assert.Equal(resultado.IdOperacao, usuario.IdOperacaoAlteracao);

        List<SessaoAutenticacao> sessoes = await ContasSinteticas.SessoesAsync(tenant, idUsuario);
        Assert.NotEmpty(sessoes);
        Assert.All(sessoes, s => Assert.NotNull(s.RevogadaEm));

        RegistroOperacaoAcesso registro = await LerRegistroAsync(tenant, resultado.IdOperacao, cancelamento);
        Assert.Equal(TipoOperacaoAcesso.DesativarConta, registro.TipoOperacao);
        Assert.Null(registro.MotivoSituacao);
    }

    [Fact]
    public async Task ReativarConta_LeSenhaProvisoriaNova_AnteriorDeixaDeValerEBloqueioAdministrativoContinua()
    {
        // Arrange: conta desativada e com bloqueio administrativo.
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres tenant = fixture.TenantA;
        (Guid idUsuario, _) = await CriarUsuarioESessaoAsync(tenant, cancelamento);
        await using (EscopoOperacoesTeste escopoDesativar = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio))
        {
            ResultadoOperacao desativada = await escopoDesativar.Servicos.GetRequiredService<CasoUsoDesativarConta>()
                .ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, idUsuario, MotivoSituacaoConta.Afastamento, cancelamento);
            Assert.True(desativada.Sucesso, $"Desativar preparatório falhou: {desativada.Codigo} - {desativada.MensagemDiagnostico}");
        }

        await ContasSinteticas.AlterarContaAsync(tenant, _relogio, idUsuario, u => u.Bloquear(_relogio.GetUtcNow(), MotivoSituacaoConta.Outro));
        const string SenhaNova = "ProvisoriaNova789!";
        _relogio.Avancar(TimeSpan.FromMinutes(5));

        // Act
        ResultadoOperacao resultado;
        await using (EscopoOperacoesTeste escopoReativar = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio, SenhaNova))
        {
            resultado = await escopoReativar.Servicos.GetRequiredService<CasoUsoReativarConta>()
                .ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, idUsuario, cancelamento);
        }

        // Assert
        Assert.True(resultado.Sucesso, $"Reativar falhou: {resultado.Codigo} - {resultado.MensagemDiagnostico}");
        UsuarioAplicacao usuario = await ContasSinteticas.ContaAsync(tenant, idUsuario);
        Assert.True(usuario.EstaAtivo);
        Assert.Null(usuario.DesativadaEm);
        Assert.Null(usuario.MotivoDesativacao);
        Assert.NotNull(usuario.BloqueadaEm);
        Assert.Equal(MotivoSituacaoConta.Outro, usuario.MotivoBloqueio);
        Assert.Equal(_relogio.GetUtcNow().Add(RegrasSenhaProvisoria.Validade), usuario.SenhaProvisoriaAte);
        Assert.Equal(PasswordVerificationResult.Success, VerificarSenha(usuario, SenhaNova));
        Assert.Equal(PasswordVerificationResult.Failed, VerificarSenha(usuario, "SenhaSegura123!"));
        Assert.All(await ContasSinteticas.SessoesAsync(tenant, idUsuario), s => Assert.NotNull(s.RevogadaEm));
    }

    [Fact]
    public async Task ReativarConta_JaAtiva_SituacaoJaAplicadaNegadaSemTrocarSenha()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres tenant = fixture.TenantA;
        (Guid idUsuario, string stampOriginal) = await CriarUsuarioESessaoAsync(tenant, cancelamento);
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio, "OutraSenhaValida1!");

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoReativarConta>()
            .ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, idUsuario, cancelamento);

        // Assert
        Assert.Equal(ResultadoOperacaoAcesso.Negado, resultado.Resultado);
        Assert.Equal("SITUACAO_JA_APLICADA", resultado.Codigo);
        UsuarioAplicacao usuario = await ContasSinteticas.ContaAsync(tenant, idUsuario);
        Assert.Equal(stampOriginal, usuario.SecurityStamp);
        Assert.Equal(PasswordVerificationResult.Success, VerificarSenha(usuario, "SenhaSegura123!"));
        RegistroOperacaoAcesso registro = await LerRegistroAsync(tenant, resultado.IdOperacao, cancelamento);
        Assert.Equal(ResultadoOperacaoAcesso.Negado, registro.Resultado);
        Assert.Equal("SITUACAO_JA_APLICADA", registro.CodigoResultado);
    }

    [Fact]
    public async Task RedefinirSenha_GravaProvisoriaRemoveLockoutRevogaSessoesEAtualizaStamp()
    {
        // Arrange: conta em lockout por tentativas.
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres tenant = fixture.TenantA;
        (Guid idUsuario, string stampOriginal) = await CriarUsuarioESessaoAsync(tenant, cancelamento);
        await using (EscopoOperacoesTeste escopoLock = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio))
        {
            // Preparo direto pelo UserManager, fora de um caso de uso: declara o operador como o
            // verificador faria, pois gravação auditável sem autor verificado é rejeitada.
            escopoLock.Servicos.GetRequiredService<IRegistroOperadorVerificado>().DefinirOperadorVerificado(tenant.LoginOperadorUm);
            UsuarioAplicacao usuarioLock = await escopoLock.Contexto.Users.SingleAsync(u => u.Id == idUsuario, cancelamento);
            GerenciadorUsuariosAplicacao mgr = escopoLock.Servicos.GetRequiredService<GerenciadorUsuariosAplicacao>();
            for (int i = 0; i < 5; i++)
            {
                await mgr.AccessFailedAsync(usuarioLock);
            }

            Assert.True(await mgr.IsLockedOutAsync(usuarioLock));
        }

        const string NovaSenha = "NovaSenhaValida456!";

        // Act
        ResultadoOperacao resultado;
        await using (EscopoOperacoesTeste escopoReset = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio, NovaSenha))
        {
            resultado = await escopoReset.Servicos.GetRequiredService<CasoUsoRedefinirSenha>()
                .ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, idUsuario, cancelamento);
        }

        // Assert
        Assert.True(resultado.Sucesso, $"Redefinir falhou: {resultado.Codigo} - {resultado.MensagemDiagnostico}");
        UsuarioAplicacao usuarioAtual = await ContasSinteticas.ContaAsync(tenant, idUsuario);
        Assert.Equal(0, usuarioAtual.AccessFailedCount);
        Assert.Null(usuarioAtual.LockoutEnd);
        Assert.NotEqual(stampOriginal, usuarioAtual.SecurityStamp);
        Assert.Equal(_relogio.GetUtcNow().Add(RegrasSenhaProvisoria.Validade), usuarioAtual.SenhaProvisoriaAte);
        Assert.Equal(PasswordVerificationResult.Success, VerificarSenha(usuarioAtual, NovaSenha));
        Assert.All(await ContasSinteticas.SessoesAsync(tenant, idUsuario), s => Assert.NotNull(s.RevogadaEm));
    }

    [Fact]
    public async Task RevogarSessoes_RevogaTodasSessoesEAtualizaStamp()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres tenant = fixture.TenantA;
        (Guid idUsuario, string stampOriginal) = await CriarUsuarioESessaoAsync(tenant, cancelamento);
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoRevogarSessoes>()
            .ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, idUsuario, cancelamento);

        // Assert
        Assert.True(resultado.Sucesso, $"Revogar falhou: {resultado.Codigo} - {resultado.MensagemDiagnostico}");
        UsuarioAplicacao usuario = await ContasSinteticas.ContaAsync(tenant, idUsuario);
        Assert.NotEqual(stampOriginal, usuario.SecurityStamp);
        Assert.All(await ContasSinteticas.SessoesAsync(tenant, idUsuario), s => Assert.NotNull(s.RevogadaEm));
    }

    [Fact]
    public async Task ConexaoRuntimeOuOwner_RetornaNegadoAntesDeMutacao()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres tenant = fixture.TenantA;
        List<ResultadoOperacao> resultados = [];

        // Act
        foreach ((string conexao, string login, string email) in new[]
                 {
                     (tenant.StringConexaoExecucao, tenant.PapelExecucao, ContasSinteticas.NovoEmail("runtime")),
                     (tenant.StringConexaoProprietario, tenant.PapelProprietario, ContasSinteticas.NovoEmail("owner")),
                 })
        {
            await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(tenant, conexao, login, _relogio);
            resultados.Add(await escopo.Servicos.GetRequiredService<CasoUsoCriarConta>()
                .ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, email, "Nome", CodigosPerfil.Usuario, false, cancelamento));
        }

        // Assert
        Assert.All(resultados, r =>
        {
            Assert.Equal(ResultadoOperacaoAcesso.Negado, r.Resultado);
            Assert.Equal("AUTORIZACAO_NEGADA", r.Codigo);
        });
    }

    [Fact]
    public async Task AlvoDivergente_RetornaNegado()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres tenant = fixture.TenantA;
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio);

        // Act: IdTenant do B no banco de A.
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoCriarConta>().ExecutarAsync(
            fixture.TenantB.IdTenant, tenant.IdAmbiente, ContasSinteticas.NovoEmail("divergente"), "Nome", CodigosPerfil.Usuario, false, cancelamento);

        // Assert
        Assert.Equal(ResultadoOperacaoAcesso.Negado, resultado.Resultado);
        Assert.Equal("ALVO_DIVERGENTE", resultado.Codigo);
    }

    [Fact]
    public async Task OperacoesEmTenantA_NaoAfetamContasEmTenantB()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres tenantA = fixture.TenantA;
        InstalacaoTestePostgres tenantB = fixture.TenantB;
        string emailComum = ContasSinteticas.NovoEmail("isolamento");
        Guid idA = await CriarContaAsync(tenantA, emailComum, "Usuário A", "SenhaTenantA123!", cancelamento);
        Guid idB = await CriarContaAsync(tenantB, emailComum, "Usuário B", "SenhaTenantB456!", cancelamento);

        // Act
        await using (EscopoOperacoesTeste escopoA = EscopoOperacoesTeste.Criar(
            tenantA, tenantA.StringConexaoOperadorUm, tenantA.LoginOperadorUm, _relogio))
        {
            ResultadoOperacao desativada = await escopoA.Servicos.GetRequiredService<CasoUsoDesativarConta>()
                .ExecutarAsync(tenantA.IdTenant, tenantA.IdAmbiente, idA, MotivoSituacaoConta.Desligamento, cancelamento);
            Assert.True(desativada.Sucesso, $"Desativar A falhou: {desativada.Codigo} - {desativada.MensagemDiagnostico}");
        }

        // Assert
        UsuarioAplicacao usuarioB = await ContasSinteticas.ContaAsync(tenantB, idB);
        Assert.True(usuarioB.EstaAtivo);
        Assert.Null(usuarioB.DesativadaEm);
        Assert.Equal("Usuário B", usuarioB.NomeExibicao);
    }

    private static PasswordVerificationResult VerificarSenha(UsuarioAplicacao usuario, string senha) =>
        new PasswordHasher<UsuarioAplicacao>().VerifyHashedPassword(usuario, usuario.PasswordHash!, senha);

    private static async Task<RegistroOperacaoAcesso> LerRegistroAsync(InstalacaoTestePostgres tenant, Guid idOperacao, CancellationToken cancelamento)
    {
        // Operador só tem INSERT em operacoes_acesso: leitura via owner.
        await using AcessoTenantDbContext contextoOwner = BancoTeste.CriarContexto(tenant.StringConexaoProprietario);
        return await contextoOwner.OperacoesAcesso.AsNoTracking().SingleAsync(r => r.IdOperacao == idOperacao, cancelamento);
    }

    private async Task<Guid> CriarContaAsync(InstalacaoTestePostgres tenant, string email, string nome, string senha, CancellationToken cancelamento)
    {
        await using EscopoOperacoesTeste escopo = EscopoOperacoesTeste.Criar(
            tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio, senha);
        ResultadoOperacao criada = await escopo.Servicos.GetRequiredService<CasoUsoCriarConta>()
            .ExecutarAsync(tenant.IdTenant, tenant.IdAmbiente, email, nome, CodigosPerfil.Usuario, false, cancelamento);
        Assert.True(criada.Sucesso, $"Criar falhou: {criada.Codigo} - {criada.MensagemDiagnostico}");
        return criada.IdUsuario!.Value;
    }

    private async Task<(Guid IdUsuario, string SecurityStamp)> CriarUsuarioESessaoAsync(InstalacaoTestePostgres tenant, CancellationToken cancelamento)
    {
        Guid idUsuario = await CriarContaAsync(tenant, ContasSinteticas.NovoEmail("user"), "Nome", "SenhaSegura123!", cancelamento);
        string securityStamp = (await ContasSinteticas.ContaAsync(tenant, idUsuario)).SecurityStamp!;

        // Sessão inserida com conexão de runtime (única com permissão de INSERT em sessoes_autenticacao)
        ContextoOperacaoTeste contextoRuntime = ContextoOperacaoTeste.Criar(_relogio, TipoAutor.Sistema, "api_runtime");
        await using AcessoTenantDbContext contextoSessao = BancoTeste.CriarContexto(tenant.StringConexaoExecucao, contextoRuntime);
        contextoSessao.Sessoes.Add(new SessaoAutenticacao
        {
            IdSessao = IdentificadorV7.Gerar(_relogio.GetUtcNow()),
            FkIdUsuario = idUsuario,
            EpocaAcesso = Guid.NewGuid(),
            TetoAbsolutoEm = contextoRuntime.InstanteOperacao.AddHours(1),
            JanelaInatividadeMinutos = 30,
            UltimoUsoEm = contextoRuntime.InstanteOperacao,
            TicketProtegido = [1, 2, 3],
        });
        await contextoSessao.SaveChangesAsync(cancelamento);
        return (idUsuario, securityStamp);
    }
}

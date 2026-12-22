namespace Platform.IntegrationTests.Operations;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application.Access.Operations;
using Platform.Domain.Access;
using Platform.Domain.Auditing;
using Platform.Domain.Identifiers;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Platform.IntegrationTests.Support;
using Platform.Tests.Common;
using Xunit;

/// <summary>
/// Perfil obrigatório na criação, conta de suporte, troca de perfil,
/// último administrador ativo sob trava, motivo de desativação e desbloqueio pelo host operacional. Recusa de regra
/// gera registro <c>Negado</c> com o código estável; o operador age inclusive sobre a conta de suporte.
/// </summary>
public sealed class TestesOperacoesPerfis(FixtureInstalacaoPostgres fixture)
    : IClassFixture<FixtureInstalacaoPostgres>, IAsyncLifetime
{
    private readonly RelogioControlavel _relogio = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    private InstalacaoTestePostgres A => fixture.TenantA;

    public async ValueTask InitializeAsync()
    {
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        foreach (InstalacaoTestePostgres tenant in new[] { fixture.TenantA, fixture.TenantB })
        {
            await BancoTeste.MigrarAsync(tenant, _relogio, cancelamento);
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData("perfil-inexistente", false, "PERFIL_DESCONHECIDO")]
    [InlineData(CodigosPerfil.Usuario, true, "SUPORTE_EXIGE_ADMINISTRADOR")]
    public async Task CriarConta_RecusaDeRegra_NegadoRegistradoSemConta(string codigoPerfil, bool contaSuporte, string codigo)
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        string email = ContasSinteticas.NovoEmail("recusada");
        await using EscopoOperacoesTeste escopo = Escopo(A);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoCriarConta>()
            .ExecutarAsync(A.IdTenant, A.IdAmbiente, email, "Nome", codigoPerfil, contaSuporte, cancelamento);

        // Assert
        Assert.Equal(ResultadoOperacaoAcesso.Negado, resultado.Resultado);
        Assert.Equal(codigo, resultado.Codigo);
        Assert.False(await escopo.Contexto.Users.AnyAsync(u => u.Email == email, cancelamento));
        RegistroOperacaoAcesso registro = await LerRegistroAsync(A, resultado.IdOperacao, cancelamento);
        Assert.Equal(ResultadoOperacaoAcesso.Negado, registro.Resultado);
        Assert.Equal(codigo, registro.CodigoResultado);
        Assert.Equal(TipoOperacaoAcesso.CriarConta, registro.TipoOperacao);
    }

    [Fact]
    public async Task CriarConta_SuporteComAdministrador_GravaContaSuporte()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        await using EscopoOperacoesTeste escopo = Escopo(A);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoCriarConta>().ExecutarAsync(
            A.IdTenant, A.IdAmbiente, ContasSinteticas.NovoEmail("suporte"), "Suporte", CodigosPerfil.Administrador, true, cancelamento);

        // Assert
        Assert.True(resultado.Sucesso, $"{resultado.Codigo} - {resultado.MensagemDiagnostico}");
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, resultado.IdUsuario!.Value);
        Assert.Equal(CodigosPerfil.Administrador, conta.CodigoPerfil);
        Assert.True(conta.ContaSuporte);
        Assert.False(conta.PrimeiroAcessoConcluido);
    }

    [Fact]
    public async Task TrocarPerfil_EncerraSessoesAtualizaStampERegistraAnteriorENovo()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        Guid idUsuario = await CriarContaAsync(A, CodigosPerfil.Usuario, false, cancelamento);
        await InserirSessaoAsync(A, idUsuario, cancelamento);
        string stampOriginal = (await ContasSinteticas.ContaAsync(A, idUsuario)).SecurityStamp!;
        await using EscopoOperacoesTeste escopo = Escopo(A);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoTrocarPerfil>()
            .ExecutarAsync(A.IdTenant, A.IdAmbiente, idUsuario, CodigosPerfil.Administrador, cancelamento);

        // Assert
        Assert.True(resultado.Sucesso, $"{resultado.Codigo} - {resultado.MensagemDiagnostico}");
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, idUsuario);
        Assert.Equal(CodigosPerfil.Administrador, conta.CodigoPerfil);
        Assert.NotEqual(stampOriginal, conta.SecurityStamp);
        Assert.Equal(TipoAutor.Operador, conta.TipoAutorAlteracao);
        Assert.Equal(A.LoginOperadorUm, conta.AutorAlteracao);
        List<SessaoAutenticacao> sessoes = await ContasSinteticas.SessoesAsync(A, idUsuario);
        Assert.NotEmpty(sessoes);
        Assert.All(sessoes, s => Assert.NotNull(s.RevogadaEm));

        RegistroOperacaoAcesso registro = await LerRegistroAsync(A, resultado.IdOperacao, cancelamento);
        Assert.Equal(TipoOperacaoAcesso.TrocarPerfil, registro.TipoOperacao);
        Assert.Equal(ResultadoOperacaoAcesso.Sucesso, registro.Resultado);
        Assert.Equal(CodigosPerfil.Usuario, registro.CodigoPerfilAnterior);
        Assert.Equal(CodigosPerfil.Administrador, registro.CodigoPerfilNovo);
    }

    [Theory]
    [InlineData(CodigosPerfil.Usuario, "PERFIL_JA_APLICADO")]
    [InlineData("perfil-inexistente", "PERFIL_DESCONHECIDO")]
    public async Task TrocarPerfil_RecusaDeRegra_NegadoRegistradoSemAlterar(string codigoPerfil, string codigo)
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        Guid idUsuario = await CriarContaAsync(A, CodigosPerfil.Usuario, false, cancelamento);
        await using EscopoOperacoesTeste escopo = Escopo(A);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoTrocarPerfil>()
            .ExecutarAsync(A.IdTenant, A.IdAmbiente, idUsuario, codigoPerfil, cancelamento);

        // Assert
        Assert.Equal(ResultadoOperacaoAcesso.Negado, resultado.Resultado);
        Assert.Equal(codigo, resultado.Codigo);
        Assert.Equal(CodigosPerfil.Usuario, (await ContasSinteticas.ContaAsync(A, idUsuario)).CodigoPerfil);
        RegistroOperacaoAcesso registro = await LerRegistroAsync(A, resultado.IdOperacao, cancelamento);
        Assert.Equal(ResultadoOperacaoAcesso.Negado, registro.Resultado);
        Assert.Equal(codigo, registro.CodigoResultado);
    }

    [Fact]
    public async Task UltimoAdministradorAtivo_NaoPerdePerfilNemEDesativado()
    {
        // Arrange: no B, um único administrador ativo.
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres b = fixture.TenantB;
        Guid idAdmin = await CriarContaAsync(b, CodigosPerfil.Administrador, false, cancelamento);
        await DeixarSoEsteAdministradorAsync(b, idAdmin, cancelamento);
        ResultadoOperacao troca;
        ResultadoOperacao desativacao;

        // Act
        await using (EscopoOperacoesTeste escopo = Escopo(b))
        {
            troca = await escopo.Servicos.GetRequiredService<CasoUsoTrocarPerfil>()
                .ExecutarAsync(b.IdTenant, b.IdAmbiente, idAdmin, CodigosPerfil.Usuario, cancelamento);
        }

        await using (EscopoOperacoesTeste escopo = Escopo(b))
        {
            desativacao = await escopo.Servicos.GetRequiredService<CasoUsoDesativarConta>()
                .ExecutarAsync(b.IdTenant, b.IdAmbiente, idAdmin, MotivoSituacaoConta.Desligamento, cancelamento);
        }

        // Assert
        foreach (ResultadoOperacao resultado in new[] { troca, desativacao })
        {
            Assert.Equal(ResultadoOperacaoAcesso.Negado, resultado.Resultado);
            Assert.Equal("ULTIMO_ADMINISTRADOR", resultado.Codigo);
            RegistroOperacaoAcesso registro = await LerRegistroAsync(b, resultado.IdOperacao, cancelamento);
            Assert.Equal(ResultadoOperacaoAcesso.Negado, registro.Resultado);
            Assert.Equal("ULTIMO_ADMINISTRADOR", registro.CodigoResultado);
        }

        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(b, idAdmin);
        Assert.Equal(CodigosPerfil.Administrador, conta.CodigoPerfil);
        Assert.True(conta.EstaAtivo);
    }

    [Fact]
    public async Task ContaSuporteAtiva_ContaComoAdministrador_EOOperadorAgeSobreEla()
    {
        // Arrange: no B, um administrador comum e uma conta de suporte.
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        InstalacaoTestePostgres b = fixture.TenantB;
        Guid idAdmin = await CriarContaAsync(b, CodigosPerfil.Administrador, false, cancelamento);
        await DeixarSoEsteAdministradorAsync(b, idAdmin, cancelamento);
        Guid idSuporte = await CriarContaAsync(b, CodigosPerfil.Administrador, true, cancelamento);
        ResultadoOperacao rebaixamento;
        ResultadoOperacao redefinicaoSuporte;
        ResultadoOperacao desativacaoSuporte;

        // Act: o comum deixa de ser administrador porque o suporte continua; depois o suporte vira o último.
        await using (EscopoOperacoesTeste escopo = Escopo(b))
        {
            rebaixamento = await escopo.Servicos.GetRequiredService<CasoUsoTrocarPerfil>()
                .ExecutarAsync(b.IdTenant, b.IdAmbiente, idAdmin, CodigosPerfil.Usuario, cancelamento);
        }

        await using (EscopoOperacoesTeste escopo = Escopo(b, "SuporteNova123!"))
        {
            redefinicaoSuporte = await escopo.Servicos.GetRequiredService<CasoUsoRedefinirSenha>()
                .ExecutarAsync(b.IdTenant, b.IdAmbiente, idSuporte, cancelamento);
        }

        await using (EscopoOperacoesTeste escopo = Escopo(b))
        {
            desativacaoSuporte = await escopo.Servicos.GetRequiredService<CasoUsoDesativarConta>()
                .ExecutarAsync(b.IdTenant, b.IdAmbiente, idSuporte, null, cancelamento);
        }

        // Assert
        Assert.True(rebaixamento.Sucesso, $"{rebaixamento.Codigo} - {rebaixamento.MensagemDiagnostico}");
        Assert.True(redefinicaoSuporte.Sucesso, $"{redefinicaoSuporte.Codigo} - {redefinicaoSuporte.MensagemDiagnostico}");
        Assert.Equal("ULTIMO_ADMINISTRADOR", desativacaoSuporte.Codigo);
        UsuarioAplicacao suporte = await ContasSinteticas.ContaAsync(b, idSuporte);
        Assert.True(suporte.EstaAtivo);
        Assert.Equal(_relogio.GetUtcNow().Add(RegrasSenhaProvisoria.Validade), suporte.SenhaProvisoriaAte);
    }

    [Theory]
    [InlineData(MotivoSituacaoConta.Desligamento)]
    [InlineData(MotivoSituacaoConta.SuspeitaUsoIndevido)]
    public async Task DesativarConta_ComMotivo_GravaMotivoNaContaENoRegistro(MotivoSituacaoConta motivo)
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        Guid idUsuario = await CriarContaAsync(A, CodigosPerfil.Usuario, false, cancelamento);
        await using EscopoOperacoesTeste escopo = Escopo(A);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoDesativarConta>()
            .ExecutarAsync(A.IdTenant, A.IdAmbiente, idUsuario, motivo, cancelamento);

        // Assert
        Assert.True(resultado.Sucesso, $"{resultado.Codigo} - {resultado.MensagemDiagnostico}");
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, idUsuario);
        Assert.False(conta.EstaAtivo);
        Assert.Equal(motivo, conta.MotivoDesativacao);
        RegistroOperacaoAcesso registro = await LerRegistroAsync(A, resultado.IdOperacao, cancelamento);
        Assert.Equal(motivo, registro.MotivoSituacao);
    }

    [Fact]
    public async Task DesativarConta_JaDesativada_SituacaoJaAplicada()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        Guid idUsuario = await CriarContaAsync(A, CodigosPerfil.Usuario, false, cancelamento);
        await ContasSinteticas.AlterarContaAsync(A, _relogio, idUsuario, u => u.Desativar(_relogio.GetUtcNow(), MotivoSituacaoConta.Afastamento));
        await using EscopoOperacoesTeste escopo = Escopo(A);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoDesativarConta>()
            .ExecutarAsync(A.IdTenant, A.IdAmbiente, idUsuario, MotivoSituacaoConta.Outro, cancelamento);

        // Assert
        Assert.Equal(ResultadoOperacaoAcesso.Negado, resultado.Resultado);
        Assert.Equal("SITUACAO_JA_APLICADA", resultado.Codigo);
        Assert.Equal(MotivoSituacaoConta.Afastamento, (await ContasSinteticas.ContaAsync(A, idUsuario)).MotivoDesativacao);
    }

    [Fact]
    public async Task Desbloquear_LimpaBloqueioAdministrativoELockoutPorTentativas()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        Guid idUsuario = await CriarContaAsync(A, CodigosPerfil.Usuario, false, cancelamento);
        await ContasSinteticas.AlterarContaAsync(A, _relogio, idUsuario, u =>
        {
            u.Bloquear(_relogio.GetUtcNow(), MotivoSituacaoConta.SuspeitaUsoIndevido);
            u.LockoutEnd = _relogio.GetUtcNow().AddMinutes(15);
            u.AccessFailedCount = 3;
        });
        await using EscopoOperacoesTeste escopo = Escopo(A);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoDesbloquearConta>()
            .ExecutarAsync(A.IdTenant, A.IdAmbiente, idUsuario, cancelamento);

        // Assert
        Assert.True(resultado.Sucesso, $"{resultado.Codigo} - {resultado.MensagemDiagnostico}");
        UsuarioAplicacao conta = await ContasSinteticas.ContaAsync(A, idUsuario);
        Assert.Null(conta.BloqueadaEm);
        Assert.Null(conta.MotivoBloqueio);
        Assert.Null(conta.LockoutEnd);
        Assert.Equal(0, conta.AccessFailedCount);
        RegistroOperacaoAcesso registro = await LerRegistroAsync(A, resultado.IdOperacao, cancelamento);
        Assert.Equal(TipoOperacaoAcesso.DesbloquearConta, registro.TipoOperacao);
        Assert.Equal(ResultadoOperacaoAcesso.Sucesso, registro.Resultado);
    }

    [Fact]
    public async Task Desbloquear_SemBloqueioNemLockout_SituacaoJaAplicada()
    {
        // Arrange
        CancellationToken cancelamento = TestContext.Current.CancellationToken;
        Guid idUsuario = await CriarContaAsync(A, CodigosPerfil.Usuario, false, cancelamento);
        await using EscopoOperacoesTeste escopo = Escopo(A);

        // Act
        ResultadoOperacao resultado = await escopo.Servicos.GetRequiredService<CasoUsoDesbloquearConta>()
            .ExecutarAsync(A.IdTenant, A.IdAmbiente, idUsuario, cancelamento);

        // Assert
        Assert.Equal(ResultadoOperacaoAcesso.Negado, resultado.Resultado);
        Assert.Equal("SITUACAO_JA_APLICADA", resultado.Codigo);
        RegistroOperacaoAcesso registro = await LerRegistroAsync(A, resultado.IdOperacao, cancelamento);
        Assert.Equal("SITUACAO_JA_APLICADA", registro.CodigoResultado);
    }

    private static async Task<RegistroOperacaoAcesso> LerRegistroAsync(InstalacaoTestePostgres tenant, Guid idOperacao, CancellationToken cancelamento)
    {
        await using AcessoTenantDbContext owner = BancoTeste.CriarContexto(tenant.StringConexaoProprietario);
        return await owner.OperacoesAcesso.AsNoTracking().SingleAsync(r => r.IdOperacao == idOperacao, cancelamento);
    }

    private EscopoOperacoesTeste Escopo(InstalacaoTestePostgres tenant, string senha = "SenhaSegura123!") =>
        EscopoOperacoesTeste.Criar(tenant, tenant.StringConexaoOperadorUm, tenant.LoginOperadorUm, _relogio, senha);

    private async Task<Guid> CriarContaAsync(InstalacaoTestePostgres tenant, string codigoPerfil, bool contaSuporte, CancellationToken cancelamento)
    {
        await using EscopoOperacoesTeste escopo = Escopo(tenant);
        ResultadoOperacao criada = await escopo.Servicos.GetRequiredService<CasoUsoCriarConta>().ExecutarAsync(
            tenant.IdTenant, tenant.IdAmbiente, ContasSinteticas.NovoEmail("perfil"), "Nome", codigoPerfil, contaSuporte, cancelamento);
        Assert.True(criada.Sucesso, $"Criar falhou: {criada.Codigo} - {criada.MensagemDiagnostico}");
        return criada.IdUsuario!.Value;
    }

    /// <summary>Desativa, fora dos casos de uso, todo outro administrador ativo do tenant (o banco é da classe).</summary>
    private async Task DeixarSoEsteAdministradorAsync(InstalacaoTestePostgres tenant, Guid idManter, CancellationToken cancelamento)
    {
        List<Guid> outros;
        await using (AcessoTenantDbContext owner = BancoTeste.CriarContexto(tenant.StringConexaoProprietario))
        {
            outros = await owner.Users.AsNoTracking()
                .Where(u => u.Id != idManter && u.EstaAtivo && u.CodigoPerfil == CodigosPerfil.Administrador)
                .Select(u => u.Id)
                .ToListAsync(cancelamento);
        }

        foreach (Guid id in outros)
        {
            await ContasSinteticas.AlterarContaAsync(tenant, _relogio, id, u => u.Desativar(_relogio.GetUtcNow(), null));
        }
    }

    private async Task InserirSessaoAsync(InstalacaoTestePostgres tenant, Guid idUsuario, CancellationToken cancelamento)
    {
        ContextoOperacaoTeste contexto = ContextoOperacaoTeste.Criar(_relogio, TipoAutor.Sistema, "api_runtime");
        await using AcessoTenantDbContext banco = BancoTeste.CriarContexto(tenant.StringConexaoExecucao, contexto);
        banco.Sessoes.Add(new SessaoAutenticacao
        {
            IdSessao = IdentificadorV7.Gerar(_relogio.GetUtcNow()),
            FkIdUsuario = idUsuario,
            EpocaAcesso = Guid.NewGuid(),
            TetoAbsolutoEm = contexto.InstanteOperacao.AddHours(1),
            JanelaInatividadeMinutos = 30,
            UltimoUsoEm = contexto.InstanteOperacao,
            TicketProtegido = [1, 2, 3],
        });
        await banco.SaveChangesAsync(cancelamento);
    }
}

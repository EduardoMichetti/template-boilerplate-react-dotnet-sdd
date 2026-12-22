namespace Platform.UnitTests.Access;

using Platform.Domain.Access;
using Xunit;

/// <summary>
/// Situação exibida, bloqueio temporário, último acesso e filtros de tempo,
/// sempre sobre o instante recebido.
/// </summary>
public sealed class TestesEstadoConta
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Situacao_SemMarcas_Ativa()
    {
        // Act
        SituacaoConta situacao = EstadoConta.Situacao(desativadaEm: null, bloqueadaEm: null, lockoutEnd: null, Agora);

        // Assert
        Assert.Equal(SituacaoConta.Ativa, situacao);
    }

    [Fact]
    public void Situacao_DesativadaPrevaleceSobreBloqueios()
    {
        // Act
        SituacaoConta situacao = EstadoConta.Situacao(Agora.AddDays(-1), Agora.AddDays(-2), Agora.AddMinutes(5), Agora);

        // Assert
        Assert.Equal(SituacaoConta.Desativada, situacao);
    }

    [Fact]
    public void Situacao_BloqueioAdministrativo_Bloqueada()
    {
        // Act
        SituacaoConta situacao = EstadoConta.Situacao(desativadaEm: null, bloqueadaEm: Agora.AddHours(-1), lockoutEnd: null, Agora);

        // Assert
        Assert.Equal(SituacaoConta.Bloqueada, situacao);
    }

    [Theory]
    [InlineData(1, SituacaoConta.Bloqueada)]
    [InlineData(0, SituacaoConta.Ativa)]
    [InlineData(-1, SituacaoConta.Ativa)]
    public void Situacao_BloqueioTemporario_SoQuandoVigente(int segundos, SituacaoConta esperada)
    {
        // Act
        SituacaoConta situacao = EstadoConta.Situacao(desativadaEm: null, bloqueadaEm: null, Agora.AddSeconds(segundos), Agora);

        // Assert
        Assert.Equal(esperada, situacao);
    }

    [Fact]
    public void BloqueioTemporarioAte_VigenteDevolveOFimEVencidoNulo()
    {
        // Act
        DateTimeOffset? vigente = EstadoConta.BloqueioTemporarioAte(Agora.AddMinutes(10), Agora);
        DateTimeOffset? vencido = EstadoConta.BloqueioTemporarioAte(Agora, Agora);
        DateTimeOffset? ausente = EstadoConta.BloqueioTemporarioAte(null, Agora);

        // Assert
        Assert.Equal(Agora.AddMinutes(10), vigente);
        Assert.Null(vencido);
        Assert.Null(ausente);
    }

    [Theory]
    [InlineData(true, false, EstadoUltimoAcesso.Registrado)]
    [InlineData(true, true, EstadoUltimoAcesso.Registrado)]
    [InlineData(false, false, EstadoUltimoAcesso.Nunca)]
    [InlineData(false, true, EstadoUltimoAcesso.Desconhecido)]
    public void UltimoAcesso_PeloRegistroEPeloPrimeiroAcesso(bool comRegistro, bool primeiroAcessoConcluido, EstadoUltimoAcesso esperado)
    {
        // Act
        EstadoUltimoAcesso estado = EstadoConta.UltimoAcesso(comRegistro ? Agora.AddDays(-3) : null, primeiroAcessoConcluido);

        // Assert
        Assert.Equal(esperado, estado);
    }

    [Theory]
    [InlineData(FiltroUltimoAcesso.Mais30Dias, 30)]
    [InlineData(FiltroUltimoAcesso.Mais90Dias, 90)]
    public void FiltroDeTempo_EstritamenteAntesDoLimite(FiltroUltimoAcesso filtro, int dias)
    {
        // Arrange
        DateTimeOffset limite = Agora.AddDays(-dias);

        // Act
        bool antes = EstadoConta.AtendeFiltro(filtro, limite.AddSeconds(-1), primeiroAcessoConcluido: true, Agora);
        bool noLimite = EstadoConta.AtendeFiltro(filtro, limite, primeiroAcessoConcluido: true, Agora);
        bool depois = EstadoConta.AtendeFiltro(filtro, limite.AddSeconds(1), primeiroAcessoConcluido: true, Agora);

        // Assert
        Assert.Equal(limite, EstadoConta.LimiteSemAcesso(filtro, Agora));
        Assert.True(antes);
        Assert.False(noLimite);
        Assert.False(depois);
    }

    [Theory]
    [InlineData(FiltroUltimoAcesso.Mais30Dias)]
    [InlineData(FiltroUltimoAcesso.Mais90Dias)]
    public void FiltroDeTempo_DesconhecidoENuncaFicamFora(FiltroUltimoAcesso filtro)
    {
        // Act
        bool desconhecido = EstadoConta.AtendeFiltro(filtro, null, primeiroAcessoConcluido: true, Agora);
        bool nunca = EstadoConta.AtendeFiltro(filtro, null, primeiroAcessoConcluido: false, Agora);

        // Assert
        Assert.False(desconhecido);
        Assert.False(nunca);
    }

    [Fact]
    public void FiltroNunca_SoOEstadoNunca()
    {
        // Act
        bool nunca = EstadoConta.AtendeFiltro(FiltroUltimoAcesso.Nunca, null, primeiroAcessoConcluido: false, Agora);
        bool desconhecido = EstadoConta.AtendeFiltro(FiltroUltimoAcesso.Nunca, null, primeiroAcessoConcluido: true, Agora);
        bool registrado = EstadoConta.AtendeFiltro(FiltroUltimoAcesso.Nunca, Agora.AddDays(-200), primeiroAcessoConcluido: false, Agora);

        // Assert
        Assert.True(nunca);
        Assert.False(desconhecido);
        Assert.False(registrado);
    }
}

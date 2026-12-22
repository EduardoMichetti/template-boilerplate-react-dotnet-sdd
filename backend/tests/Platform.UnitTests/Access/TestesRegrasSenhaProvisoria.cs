namespace Platform.UnitTests.Access;

using Platform.Domain.Access;
using Platform.Tests.Common;
using Xunit;

/// <summary>
/// Senha provisória: prazo fixo de 7 dias e situação derivada do instante do relógio.
/// </summary>
public sealed class TestesRegrasSenhaProvisoria
{
    private static readonly DateTimeOffset Inicio = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Validade_SeteDias()
    {
        // Assert
        Assert.Equal(TimeSpan.FromDays(7), RegrasSenhaProvisoria.Validade);
    }

    [Fact]
    public void Vencimento_AgoraMaisAValidade()
    {
        // Arrange
        RelogioControlavel relogio = new(Inicio);

        // Act
        DateTimeOffset vencimento = RegrasSenhaProvisoria.Vencimento(relogio.GetUtcNow());

        // Assert
        Assert.Equal(Inicio.AddDays(7), vencimento);
    }

    [Fact]
    public void SemPrazo_Definitiva()
    {
        // Act
        SituacaoSenha situacao = RegrasSenhaProvisoria.Situacao(null, Inicio);

        // Assert
        Assert.Equal(SituacaoSenha.Definitiva, situacao);
    }

    [Fact]
    public void UmSegundoAntesDoVencimento_Provisoria()
    {
        // Arrange
        RelogioControlavel relogio = new(Inicio);
        DateTimeOffset vencimento = RegrasSenhaProvisoria.Vencimento(relogio.GetUtcNow());
        relogio.Avancar(RegrasSenhaProvisoria.Validade - TimeSpan.FromSeconds(1));

        // Act
        SituacaoSenha situacao = RegrasSenhaProvisoria.Situacao(vencimento, relogio.GetUtcNow());

        // Assert
        Assert.Equal(SituacaoSenha.Provisoria, situacao);
    }

    [Fact]
    public void NoInstanteDoVencimento_ProvisoriaVencida()
    {
        // Arrange
        RelogioControlavel relogio = new(Inicio);
        DateTimeOffset vencimento = RegrasSenhaProvisoria.Vencimento(relogio.GetUtcNow());
        relogio.Avancar(RegrasSenhaProvisoria.Validade);

        // Act
        SituacaoSenha situacao = RegrasSenhaProvisoria.Situacao(vencimento, relogio.GetUtcNow());

        // Assert
        Assert.Equal(SituacaoSenha.ProvisoriaVencida, situacao);
    }

    [Fact]
    public void UmSegundoDepoisDoVencimento_ProvisoriaVencida()
    {
        // Arrange
        RelogioControlavel relogio = new(Inicio);
        DateTimeOffset vencimento = RegrasSenhaProvisoria.Vencimento(relogio.GetUtcNow());
        relogio.Avancar(RegrasSenhaProvisoria.Validade + TimeSpan.FromSeconds(1));

        // Act
        SituacaoSenha situacao = RegrasSenhaProvisoria.Situacao(vencimento, relogio.GetUtcNow());

        // Assert
        Assert.Equal(SituacaoSenha.ProvisoriaVencida, situacao);
    }
}

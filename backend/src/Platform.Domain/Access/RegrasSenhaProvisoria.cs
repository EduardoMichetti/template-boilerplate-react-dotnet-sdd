namespace Platform.Domain.Access;

/// <summary>
/// Regras da senha provisória, usadas pela interface e pela CLI: toda senha definida por outra
/// pessoa (criação, redefinição, reativação) vence em <see cref="Validade"/>.
/// </summary>
public static class RegrasSenhaProvisoria
{
    /// <summary>
    /// Prazo fixo da senha provisória (aprovado em 2026-12-17; não vem de configuração).
    /// </summary>
    public static readonly TimeSpan Validade = TimeSpan.FromDays(7);

    /// <summary>
    /// Instante em que uma senha provisória definida agora vence.
    /// </summary>
    /// <param name="agora">Instante da operação (do <see cref="TimeProvider"/>).</param>
    /// <returns><c>agora + Validade</c>.</returns>
    public static DateTimeOffset Vencimento(DateTimeOffset agora) => agora.Add(Validade);

    /// <summary>
    /// Situação da senha: definitiva sem prazo; provisória antes do vencimento; vencida a partir dele.
    /// </summary>
    /// <param name="senhaProvisoriaAte">Vencimento gravado na conta, ou nulo.</param>
    /// <param name="agora">Instante da operação (do <see cref="TimeProvider"/>).</param>
    /// <returns>Situação derivada.</returns>
    public static SituacaoSenha Situacao(DateTimeOffset? senhaProvisoriaAte, DateTimeOffset agora) =>
        senhaProvisoriaAte switch
        {
            null => SituacaoSenha.Definitiva,
            { } vencimento when vencimento > agora => SituacaoSenha.Provisoria,
            _ => SituacaoSenha.ProvisoriaVencida,
        };
}

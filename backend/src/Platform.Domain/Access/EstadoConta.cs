namespace Platform.Domain.Access;

/// <summary>
/// Derivações do estado da conta: situação, bloqueio temporário vigente e último
/// acesso. Funções puras do instante informado, a mesma regra da lista, do detalhe e das ações.
/// </summary>
public static class EstadoConta
{
    /// <summary>
    /// Situação: desativada prevalece; depois bloqueada (administrativo ou temporário vigente); senão ativa.
    /// </summary>
    /// <param name="desativadaEm">Instante da desativação.</param>
    /// <param name="bloqueadaEm">Instante do bloqueio administrativo.</param>
    /// <param name="lockoutEnd">Fim do bloqueio temporário por tentativas.</param>
    /// <param name="agora">Instante atual.</param>
    /// <returns>Situação derivada.</returns>
    public static SituacaoConta Situacao(DateTimeOffset? desativadaEm, DateTimeOffset? bloqueadaEm, DateTimeOffset? lockoutEnd, DateTimeOffset agora)
    {
        if (desativadaEm is not null)
        {
            return SituacaoConta.Desativada;
        }

        return bloqueadaEm is not null || BloqueioTemporarioAte(lockoutEnd, agora) is not null
            ? SituacaoConta.Bloqueada
            : SituacaoConta.Ativa;
    }

    /// <summary>
    /// Fim do bloqueio temporário quando ainda vigente (estritamente depois de <paramref name="agora"/>).
    /// </summary>
    /// <param name="lockoutEnd">Fim gravado pelo Identity.</param>
    /// <param name="agora">Instante atual.</param>
    /// <returns>O fim, ou <c>null</c> quando ausente ou vencido.</returns>
    public static DateTimeOffset? BloqueioTemporarioAte(DateTimeOffset? lockoutEnd, DateTimeOffset agora) =>
        lockoutEnd is { } fim && fim > agora ? fim : null;

    /// <summary>
    /// Estado do último acesso.
    /// </summary>
    /// <param name="ultimoAcessoEm">Último acesso registrado.</param>
    /// <param name="primeiroAcessoConcluido">A conta já trocou a senha provisória da criação.</param>
    /// <returns>Registrado, nunca ou desconhecido.</returns>
    public static EstadoUltimoAcesso UltimoAcesso(DateTimeOffset? ultimoAcessoEm, bool primeiroAcessoConcluido) =>
        ultimoAcessoEm is not null
            ? EstadoUltimoAcesso.Registrado
            : primeiroAcessoConcluido ? EstadoUltimoAcesso.Desconhecido : EstadoUltimoAcesso.Nunca;

    /// <summary>
    /// Limite dos filtros de tempo: o último acesso precisa ser estritamente anterior a ele.
    /// </summary>
    /// <param name="filtro">Filtro de tempo.</param>
    /// <param name="agora">Instante atual.</param>
    /// <returns><paramref name="agora"/> menos 30 ou 90 dias.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Para <see cref="FiltroUltimoAcesso.Nunca"/>, que não tem limite.</exception>
    public static DateTimeOffset LimiteSemAcesso(FiltroUltimoAcesso filtro, DateTimeOffset agora) =>
        filtro switch
        {
            FiltroUltimoAcesso.Mais30Dias => agora.AddDays(-30),
            FiltroUltimoAcesso.Mais90Dias => agora.AddDays(-90),
            _ => throw new ArgumentOutOfRangeException(nameof(filtro), filtro, "Filtro sem limite de tempo."),
        };

    /// <summary>
    /// Se a conta atende ao filtro de último acesso. Nos filtros de tempo, contas sem registro ficam fora.
    /// </summary>
    /// <param name="filtro">Filtro.</param>
    /// <param name="ultimoAcessoEm">Último acesso registrado.</param>
    /// <param name="primeiroAcessoConcluido">A conta já trocou a senha provisória da criação.</param>
    /// <param name="agora">Instante atual.</param>
    /// <returns><c>true</c> quando atende.</returns>
    public static bool AtendeFiltro(FiltroUltimoAcesso filtro, DateTimeOffset? ultimoAcessoEm, bool primeiroAcessoConcluido, DateTimeOffset agora) =>
        filtro == FiltroUltimoAcesso.Nunca
            ? UltimoAcesso(ultimoAcessoEm, primeiroAcessoConcluido) == EstadoUltimoAcesso.Nunca
            : ultimoAcessoEm is { } acesso && acesso < LimiteSemAcesso(filtro, agora);
}

namespace Platform.Application.Access;

using Platform.Application.Access.Accounts;
using Platform.Domain.Access;

/// <summary>
/// Valores do vocabulário da conta publicados no contrato HTTP: os enums persistidos
/// em português e os valores em inglês do contrato. Única tradução entre os dois lados.
/// </summary>
public static class ValoresContratoConta
{
    private static readonly IReadOnlyList<string> ValoresSituacaoSenha = ["definitive", "provisional", "provisionalExpired"];

    /// <summary>Valores de <c>ThemePreference</c>, na ordem de <see cref="PreferenciaTema"/>.</summary>
    public static IReadOnlyList<string> ValoresPreferenciaTema { get; } = ["system", "light", "dark"];

    /// <summary>Valores de <c>StatusReason</c>, na ordem de <see cref="MotivoSituacaoConta"/>.</summary>
    public static IReadOnlyList<string> ValoresMotivo { get; } = ["dismissal", "leave", "suspectedMisuse", "other"];

    /// <summary>Valores de <c>AccountStatus</c>, na ordem de <see cref="SituacaoConta"/>.</summary>
    public static IReadOnlyList<string> ValoresSituacaoConta { get; } = ["active", "blocked", "deactivated"];

    /// <summary>Valores de <c>LastAccessState</c>, na ordem de <see cref="EstadoUltimoAcesso"/>.</summary>
    public static IReadOnlyList<string> ValoresEstadoUltimoAcesso { get; } = ["recorded", "never", "unknown"];

    /// <summary>Valores do parâmetro <c>lastAccess</c>, na ordem de <see cref="FiltroUltimoAcesso"/>.</summary>
    public static IReadOnlyList<string> ValoresFiltroUltimoAcesso { get; } = ["never", "over30", "over90"];

    /// <summary>Valores do parâmetro <c>sort</c>, na ordem de <see cref="OrdemContas"/>.</summary>
    public static IReadOnlyList<string> ValoresOrdemContas { get; } = ["name", "lastAccess"];

    /// <summary>Valores de <c>AccountAction</c>, na ordem de <see cref="AcaoConta"/>.</summary>
    public static IReadOnlyList<string> ValoresAcaoConta { get; } =
        ["correctData", "changeProfile", "block", "unblock", "deactivate", "reactivate", "resetPassword", "endSessions"];

    /// <summary>Valor publicado da preferência de tema.</summary>
    /// <param name="preferencia">Preferência persistida.</param>
    /// <returns><c>system</c>, <c>light</c> ou <c>dark</c>.</returns>
    public static string ParaContrato(this PreferenciaTema preferencia) => ValoresPreferenciaTema[(int)preferencia];

    /// <summary>Valor publicado do motivo de situação.</summary>
    /// <param name="motivo">Motivo persistido.</param>
    /// <returns><c>dismissal</c>, <c>leave</c>, <c>suspectedMisuse</c> ou <c>other</c>.</returns>
    public static string ParaContrato(this MotivoSituacaoConta motivo) => ValoresMotivo[(int)motivo];

    /// <summary>Valor publicado da situação da senha.</summary>
    /// <param name="situacao">Situação derivada.</param>
    /// <returns><c>definitive</c>, <c>provisional</c> ou <c>provisionalExpired</c>.</returns>
    public static string ParaContrato(this SituacaoSenha situacao) => ValoresSituacaoSenha[(int)situacao];

    /// <summary>Valor publicado da situação da conta.</summary>
    /// <param name="situacao">Situação derivada.</param>
    /// <returns><c>active</c>, <c>blocked</c> ou <c>deactivated</c>.</returns>
    public static string ParaContrato(this SituacaoConta situacao) => ValoresSituacaoConta[(int)situacao];

    /// <summary>Valor publicado do estado do último acesso.</summary>
    /// <param name="estado">Estado derivado.</param>
    /// <returns><c>recorded</c>, <c>never</c> ou <c>unknown</c>.</returns>
    public static string ParaContrato(this EstadoUltimoAcesso estado) => ValoresEstadoUltimoAcesso[(int)estado];

    /// <summary>Valor publicado da ação disponível.</summary>
    /// <param name="acao">Ação.</param>
    /// <returns>Valor de <c>AccountAction</c>.</returns>
    public static string ParaContrato(this AcaoConta acao) => ValoresAcaoConta[(int)acao];

    /// <summary>Lê a situação de conta publicada (comparação ordinal exata).</summary>
    /// <param name="valor">Valor do contrato.</param>
    /// <param name="situacao">Situação lida.</param>
    /// <returns><c>true</c> quando o valor pertence ao contrato.</returns>
    public static bool TentarLerSituacaoConta(string? valor, out SituacaoConta situacao)
    {
        int indice = IndiceDe(ValoresSituacaoConta, valor);
        situacao = indice >= 0 ? (SituacaoConta)indice : default;
        return indice >= 0;
    }

    /// <summary>Lê o filtro de último acesso publicado (comparação ordinal exata).</summary>
    /// <param name="valor">Valor do contrato.</param>
    /// <param name="filtro">Filtro lido.</param>
    /// <returns><c>true</c> quando o valor pertence ao contrato.</returns>
    public static bool TentarLerFiltroUltimoAcesso(string? valor, out FiltroUltimoAcesso filtro)
    {
        int indice = IndiceDe(ValoresFiltroUltimoAcesso, valor);
        filtro = indice >= 0 ? (FiltroUltimoAcesso)indice : default;
        return indice >= 0;
    }

    /// <summary>Lê a ordem da lista publicada (comparação ordinal exata).</summary>
    /// <param name="valor">Valor do contrato.</param>
    /// <param name="ordem">Ordem lida.</param>
    /// <returns><c>true</c> quando o valor pertence ao contrato.</returns>
    public static bool TentarLerOrdemContas(string? valor, out OrdemContas ordem)
    {
        int indice = IndiceDe(ValoresOrdemContas, valor);
        ordem = indice >= 0 ? (OrdemContas)indice : default;
        return indice >= 0;
    }

    /// <summary>Lê a preferência de tema publicada (comparação ordinal exata).</summary>
    /// <param name="valor">Valor do contrato.</param>
    /// <param name="preferencia">Preferência lida.</param>
    /// <returns><c>true</c> quando o valor pertence ao contrato.</returns>
    public static bool TentarLerPreferenciaTema(string? valor, out PreferenciaTema preferencia)
    {
        int indice = IndiceDe(ValoresPreferenciaTema, valor);
        preferencia = indice >= 0 ? (PreferenciaTema)indice : default;
        return indice >= 0;
    }

    /// <summary>Lê o motivo de situação publicado (comparação ordinal exata).</summary>
    /// <param name="valor">Valor do contrato.</param>
    /// <param name="motivo">Motivo lido.</param>
    /// <returns><c>true</c> quando o valor pertence ao contrato.</returns>
    public static bool TentarLerMotivo(string? valor, out MotivoSituacaoConta motivo)
    {
        int indice = IndiceDe(ValoresMotivo, valor);
        motivo = indice >= 0 ? (MotivoSituacaoConta)indice : default;
        return indice >= 0;
    }

    private static int IndiceDe(IReadOnlyList<string> valores, string? valor)
    {
        for (int i = 0; i < valores.Count; i++)
        {
            if (string.Equals(valores[i], valor, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}

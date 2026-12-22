namespace Platform.Application.Access.Operations;

using Platform.Domain.Access;

/// <summary>
/// Vocabulário da conta na CLI: <c>--motivo</c> e os campos de <c>acesso revisar</c>,
/// em português como os comandos. Única tradução entre os enums e a linha de comando.
/// </summary>
public static class ValoresCliConta
{
    private static readonly IReadOnlyList<string> ValoresSenhaProvisoria = ["nenhuma", "pendente", "vencida"];

    /// <summary>Valores de <c>--motivo</c>, na ordem de <see cref="MotivoSituacaoConta"/>.</summary>
    public static IReadOnlyList<string> ValoresMotivo { get; } = ["desligamento", "afastamento", "suspeita-uso-indevido", "outro"];

    /// <summary>Situação ativa (sem desativação nem bloqueio).</summary>
    public const string SituacaoAtiva = "ativa";

    /// <summary>Situação bloqueada (administrativo ou temporário vigente).</summary>
    public const string SituacaoBloqueada = "bloqueada";

    /// <summary>Situação desativada.</summary>
    public const string SituacaoDesativada = "desativada";

    /// <summary>Valor de <c>--motivo</c> do motivo.</summary>
    /// <param name="motivo">Motivo persistido.</param>
    /// <returns>Valor da CLI.</returns>
    public static string ParaCli(this MotivoSituacaoConta motivo) => ValoresMotivo[(int)motivo];

    /// <summary>Valor de <c>senhaProvisoria</c> em <c>acesso revisar</c>.</summary>
    /// <param name="situacao">Situação derivada da senha.</param>
    /// <returns><c>nenhuma</c>, <c>pendente</c> ou <c>vencida</c>.</returns>
    public static string ParaCli(this SituacaoSenha situacao) => ValoresSenhaProvisoria[(int)situacao];

    /// <summary>Lê <c>--motivo</c> (comparação ordinal exata).</summary>
    /// <param name="valor">Valor informado.</param>
    /// <param name="motivo">Motivo lido.</param>
    /// <returns><c>true</c> quando o valor pertence à lista.</returns>
    public static bool TentarLerMotivo(string? valor, out MotivoSituacaoConta motivo)
    {
        for (int i = 0; i < ValoresMotivo.Count; i++)
        {
            if (string.Equals(ValoresMotivo[i], valor, StringComparison.Ordinal))
            {
                motivo = (MotivoSituacaoConta)i;
                return true;
            }
        }

        motivo = default;
        return false;
    }
}

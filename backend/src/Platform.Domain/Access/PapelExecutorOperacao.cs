namespace Platform.Domain.Access;

/// <summary>
/// Papel de quem executou a operação: na CLI, determinado pelo grupo
/// PostgreSQL do login conectado (<c>&lt;banco&gt;_operador</c> ou <c>&lt;banco&gt;_agendador</c>), nunca por
/// argumento; na interface, a conta autenticada (<see cref="Usuario"/>).
/// </summary>
public enum PapelExecutorOperacao
{
    /// <summary>Operador humano, membro de <c>&lt;banco&gt;_operador</c>.</summary>
    Operador = 0,

    /// <summary>Login do agendador, membro de <c>&lt;banco&gt;_agendador</c>; só executa <c>sessao limpar</c>.</summary>
    Agendador = 1,

    /// <summary>Conta autenticada na interface; autoria em <c>IdUsuarioAutor</c>, sem login PostgreSQL.</summary>
    Usuario = 2
}

/// <summary>
/// Regra do papel do executor, a mesma do CHECK <c>ck_operacoes_acesso_papel_executor</c>.
/// </summary>
public static class RegrasPapelExecutor
{
    /// <summary>
    /// Indica se o papel pode executar a operação: <c>Operador</c> executa todas; <c>Agendador</c>, só
    /// <see cref="TipoOperacaoAcesso.LimparSessoes"/>; <c>Usuario</c>, as da interface (fora as de manutenção da
    /// instalação e as de permissão individual, que deixaram de existir).
    /// </summary>
    /// <param name="papel">Papel do executor.</param>
    /// <param name="tipo">Operação pretendida.</param>
    /// <returns><see langword="true"/> quando o papel é conhecido e admite a operação.</returns>
    public static bool PodeExecutar(this PapelExecutorOperacao papel, TipoOperacaoAcesso tipo) =>
        papel switch
        {
            PapelExecutorOperacao.Operador => true,
            PapelExecutorOperacao.Agendador => tipo == TipoOperacaoAcesso.LimparSessoes,
            PapelExecutorOperacao.Usuario => !ForaDaInterface.Contains(tipo),
            _ => false,
        };

    /// <summary>
    /// Operações que a conta autenticada nunca executa (mesma lista do CHECK).
    /// </summary>
    public static IReadOnlyList<TipoOperacaoAcesso> ForaDaInterface { get; } =
    [
        TipoOperacaoAcesso.LimparSessoes,
        TipoOperacaoAcesso.RevogarTodasSessoes,
        TipoOperacaoAcesso.RevisarAcesso,
        TipoOperacaoAcesso.ConcederPermissao,
        TipoOperacaoAcesso.RevogarPermissao,
    ];
}

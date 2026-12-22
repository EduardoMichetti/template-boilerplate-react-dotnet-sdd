namespace Platform.Application.Access.Operations.Ports;

using Platform.Domain.Access;

/// <summary>
/// Estado da conta lido para <c>acesso revisar</c>, sem interpretação do catálogo.
/// </summary>
/// <param name="IdUsuario">Id da conta.</param>
/// <param name="Email">Email da conta.</param>
/// <param name="NomeExibicao">Nome de exibição.</param>
/// <param name="CodigoPerfil">Perfil gravado (conhecido ou não).</param>
/// <param name="ContaSuporte">Conta de suporte do mantenedor.</param>
/// <param name="SenhaProvisoriaAte">Vencimento da senha provisória, quando houver.</param>
/// <param name="UltimoAcessoEm">Último login, quando registrado.</param>
/// <param name="BloqueadaEm">Bloqueio administrativo, quando houver.</param>
/// <param name="MotivoBloqueio">Motivo do bloqueio administrativo.</param>
/// <param name="DesativadaEm">Desativação, quando houver.</param>
/// <param name="MotivoDesativacao">Motivo da desativação.</param>
/// <param name="BloqueadaAte">Fim do bloqueio temporário por tentativas (<c>LockoutEnd</c>), quando houver.</param>
public sealed record ContaLidaRevisao(
    Guid IdUsuario,
    string Email,
    string NomeExibicao,
    string CodigoPerfil,
    bool ContaSuporte,
    DateTimeOffset? SenhaProvisoriaAte,
    DateTimeOffset? UltimoAcessoEm,
    DateTimeOffset? BloqueadaEm,
    MotivoSituacaoConta? MotivoBloqueio,
    DateTimeOffset? DesativadaEm,
    MotivoSituacaoConta? MotivoDesativacao,
    DateTimeOffset? BloqueadaAte);

/// <summary>
/// Porta de leitura para <c>acesso revisar</c>: pré-condição de
/// sessões e lista de contas. Não altera nada.
/// </summary>
public interface ILeituraRevisaoAcesso
{
    /// <summary>
    /// Indica se existe sessão com <c>RevogadaEm</c> nulo e expiração efetiva futura em relação ao instante.
    /// </summary>
    /// <param name="instante">Instante da operação.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns><c>true</c> quando há sessão vigente não revogada.</returns>
    Task<bool> ExisteSessaoVigenteNaoRevogadaAsync(DateTimeOffset instante, CancellationToken tokenCancelamento = default);

    /// <summary>
    /// Lista as contas da instalação com o estado atual.
    /// </summary>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Contas, em qualquer ordem.</returns>
    Task<IReadOnlyList<ContaLidaRevisao>> ListarContasAsync(CancellationToken tokenCancelamento = default);
}

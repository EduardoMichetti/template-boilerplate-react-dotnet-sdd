namespace Platform.Application.Access.Operations;

using Platform.Application.Access.Operations.Ports;
using Platform.Domain.Access;

/// <summary>
/// Caso de uso de <c>conta redefinir-senha</c>: senha gravada como provisória
/// (+<see cref="RegrasSenhaProvisoria.Validade"/>), remoção do lockout, revogação das sessões e novo SecurityStamp.
/// </summary>
public sealed class CasoUsoRedefinirSenha(
    ExecucaoAcaoContaOperador execucao,
    IManutencaoContas manutencaoContas,
    IProvedorSenha provedorSenha)
{
    /// <summary>
    /// Executa a redefinição de senha.
    /// </summary>
    public Task<ResultadoOperacao> ExecutarAsync(
        Guid idTenant,
        Guid idAmbiente,
        Guid idUsuario,
        CancellationToken tokenCancelamento = default) =>
        execucao.ExecutarAsync(
            new AcaoContaOperador(
                idTenant,
                idAmbiente,
                idUsuario,
                TipoOperacaoAcesso.RedefinirSenha,
                (senha, agora, token) => manutencaoContas.RedefinirSenhaAsync(
                    idUsuario, senha!, RegrasSenhaProvisoria.Vencimento(agora), token),
                "Falha ao redefinir senha.",
                LerSenha: provedorSenha.ObterSenhaComConfirmacaoAsync),
            tokenCancelamento);
}

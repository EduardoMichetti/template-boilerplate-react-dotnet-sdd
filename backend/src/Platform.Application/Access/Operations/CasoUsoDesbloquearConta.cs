namespace Platform.Application.Access.Operations;

using Platform.Application.Access.Operations.Ports;
using Platform.Domain.Access;

/// <summary>
/// Caso de uso de <c>conta desbloquear</c>: limpa o bloqueio administrativo e o temporário por
/// tentativas; sem nenhum dos dois, <c>SITUACAO_JA_APLICADA</c>.
/// </summary>
public sealed class CasoUsoDesbloquearConta(ExecucaoAcaoContaOperador execucao, IManutencaoContas manutencaoContas)
{
    /// <summary>
    /// Executa o desbloqueio.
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
                TipoOperacaoAcesso.DesbloquearConta,
                (_, agora, token) => manutencaoContas.DesbloquearContaAsync(idUsuario, agora, token),
                "Falha ao desbloquear conta."),
            tokenCancelamento);
}

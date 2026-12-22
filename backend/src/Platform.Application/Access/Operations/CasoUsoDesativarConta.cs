namespace Platform.Application.Access.Operations;

using Platform.Application.Access.Operations.Ports;
using Platform.Domain.Access;

/// <summary>
/// Caso de uso de <c>conta desativar</c>: motivo opcional, revogação atômica das
/// sessões e último administrador sob a trava.
/// </summary>
public sealed class CasoUsoDesativarConta(ExecucaoAcaoContaOperador execucao, IManutencaoContas manutencaoContas)
{
    /// <summary>
    /// Executa a desativação da conta.
    /// </summary>
    public Task<ResultadoOperacao> ExecutarAsync(
        Guid idTenant,
        Guid idAmbiente,
        Guid idUsuario,
        MotivoSituacaoConta? motivo,
        CancellationToken tokenCancelamento = default) =>
        execucao.ExecutarAsync(
            new AcaoContaOperador(
                idTenant,
                idAmbiente,
                idUsuario,
                TipoOperacaoAcesso.DesativarConta,
                (_, agora, token) => manutencaoContas.DesativarContaAsync(idUsuario, agora, motivo, token),
                "Falha ao desativar conta."),
            tokenCancelamento);
}

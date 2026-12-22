namespace Platform.Application.Access.Operations;

using Platform.Application.Access.Operations.Ports;
using Platform.Domain.Access;

/// <summary>
/// Caso de uso de <c>conta reativar</c>: lê a senha provisória nova (prompt ou pipe);
/// a anterior deixa de valer; o bloqueio administrativo continua; nenhuma sessão volta.
/// </summary>
public sealed class CasoUsoReativarConta(
    ExecucaoAcaoContaOperador execucao,
    IManutencaoContas manutencaoContas,
    IProvedorSenha provedorSenha)
{
    /// <summary>
    /// Executa a reativação da conta.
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
                TipoOperacaoAcesso.ReativarConta,
                (senha, agora, token) => manutencaoContas.ReativarContaAsync(
                    idUsuario, senha!, RegrasSenhaProvisoria.Vencimento(agora), token),
                "Falha ao reativar conta.",
                LerSenha: provedorSenha.ObterSenhaComConfirmacaoAsync),
            tokenCancelamento);
}

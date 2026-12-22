namespace Platform.Application.Access.Ports;

using Platform.Domain.Access;
using Platform.Domain.Results;

/// <summary>
/// Gravações da própria conta autenticada. Sucesso grava o histórico na mesma
/// transação (exceto o tema); falha ao gravar → rollback e 503; recusas não geram registro.
/// </summary>
public interface IRepositorioMinhaConta
{
    /// <summary>
    /// Troca a própria senha numa transação: provisória vencida → <c>CONTA_SENHA_PROVISORIA_VENCIDA</c>;
    /// atual errada conta falha (e, se confirmar o bloqueio temporário, revoga todas as sessões) →
    /// <c>CONTA_SENHA_ATUAL_INCORRETA</c>; nova igual à atual → <c>CONTA_SENHA_IGUAL_ATUAL</c>; senão grava o
    /// hash, marca a senha como definitiva e o primeiro acesso como concluído, troca o carimbo, revoga todas as
    /// sessões, emite a sessão nova e registra <c>TrocarPropriaSenha</c>.
    /// </summary>
    /// <param name="troca">Dados da troca.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A sessão nova, ou o erro esperado.</returns>
    Task<Resultado<SessaoEmitida>> TrocarSenhaAsync(TrocaPropriaSenha troca, CancellationToken tokenCancelamento);

    /// <summary>
    /// Corrige o próprio nome de exibição e registra <c>CorrigirProprioNome</c> com o anterior e o novo.
    /// Nome igual ao atual é sucesso sem gravação nem registro. Conflito → <c>CONTA_ALTERACAO_CONCORRENTE</c>.
    /// </summary>
    /// <param name="idUsuario">Conta autenticada.</param>
    /// <param name="nomeExibicao">Nome já aparado.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Sucesso ou erro esperado.</returns>
    Task<Resultado> CorrigirNomeAsync(Guid idUsuario, string nomeExibicao, CancellationToken tokenCancelamento);

    /// <summary>
    /// Grava a preferência de tema, sem registro no histórico. Idempotente.
    /// </summary>
    /// <param name="idUsuario">Conta autenticada.</param>
    /// <param name="tema">Tema escolhido.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Sucesso ou erro esperado.</returns>
    Task<Resultado> GravarTemaAsync(Guid idUsuario, PreferenciaTema tema, CancellationToken tokenCancelamento);
}

/// <summary>
/// Dados da troca da própria senha.
/// </summary>
/// <param name="Atual">Sessão corrente (a conta e a sessão substituída).</param>
/// <param name="SenhaAtual">Senha atual informada.</param>
/// <param name="NovaSenha">Nova senha, já no formato da política.</param>
/// <param name="NovaSessao">Sessão nova a emitir na mesma transação.</param>
public sealed record TrocaPropriaSenha(SessaoCorrente Atual, string SenhaAtual, string NovaSenha, SessaoPendente NovaSessao);

/// <summary>
/// Sessão nova montada pelo caso de uso antes do carimbo de segurança novo existir: o adaptador chama
/// <paramref name="ProtegerTicket"/> com o carimbo gravado na transação.
/// </summary>
/// <param name="IdSessao">UUID v7 do instante da operação.</param>
/// <param name="EpocaAcesso">Geração vigente no marcador.</param>
/// <param name="TetoAbsolutoEm">Teto absoluto novo.</param>
/// <param name="JanelaInatividadeMinutos">Janela de inatividade vigente.</param>
/// <param name="ProtegerTicket">Protege o ticket com o carimbo novo.</param>
public sealed record SessaoPendente(
    Guid IdSessao,
    Guid EpocaAcesso,
    DateTimeOffset TetoAbsolutoEm,
    int JanelaInatividadeMinutos,
    Func<string, byte[]> ProtegerTicket);

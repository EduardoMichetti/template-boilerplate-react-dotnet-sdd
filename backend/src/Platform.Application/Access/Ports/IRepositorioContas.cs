namespace Platform.Application.Access.Ports;

using Platform.Application.Access.Accounts;
using Platform.Domain.Access;
using Platform.Domain.Results;

/// <summary>
/// Leitura e administração das contas da empresa pela interface. Cada sucesso
/// grava exatamente um registro <c>Sucesso</c> no histórico, na mesma transação; falha ao gravar → rollback e
/// 503; recusas não geram registro.
/// </summary>
public interface IRepositorioContas
{
    /// <summary>
    /// Lista numa consulta: busca com <c>ILIKE</c> escapado no nome e no e-mail normalizado, filtros,
    /// contagem na mesma transação, ordem com desempate por <c>IdUsuario</c> e <c>OFFSET/LIMIT</c>.
    /// </summary>
    /// <param name="filtro">Filtros e página.</param>
    /// <param name="agora">Instante das derivações (situação e último acesso).</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Contas da página e o total.</returns>
    Task<PaginaDadosContas> ListarAsync(FiltroContas filtro, DateTimeOffset agora, CancellationToken tokenCancelamento);

    /// <summary>
    /// Lê uma conta.
    /// </summary>
    /// <param name="idUsuario">Conta.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Os dados, ou <c>null</c>.</returns>
    Task<DadosConta?> ConsultarAsync(Guid idUsuario, CancellationToken tokenCancelamento);

    /// <summary>
    /// Cria a conta com senha provisória e registra <c>CriarConta</c>. E-mail em uso (em qualquer situação,
    /// sem diferenciar maiúsculas) → <c>CONTA_EMAIL_JA_CADASTRADO</c>, também na corrida.
    /// </summary>
    /// <param name="nova">Dados da conta nova.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A conta criada, ou o erro esperado.</returns>
    Task<Resultado<DadosConta>> CriarAsync(NovaConta nova, CancellationToken tokenCancelamento);

    /// <summary>
    /// Executa um comando numa transação: trava do último administrador nas ações que podem reduzir
    /// administradores ativos; leitura da conta (404); <paramref name="regras"/> sobre o estado lido; regra do
    /// último administrador; mudança; encerramento das sessões quando a ação encerra; registro; commit.
    /// Conflito de gravação → <c>CONTA_ALTERACAO_CONCORRENTE</c>; e-mail em uso → <c>CONTA_EMAIL_JA_CADASTRADO</c>.
    /// </summary>
    /// <param name="comando">Comando.</param>
    /// <param name="regras">Regras da ação sobre o estado lido (<see cref="RegrasAcoesConta"/>).</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A conta depois da ação, ou o erro esperado.</returns>
    Task<Resultado<DadosConta>> ExecutarAsync(ComandoConta comando, Func<DadosConta, Erro?> regras, CancellationToken tokenCancelamento);
}

/// <summary>
/// Conta nova pela interface.
/// </summary>
/// <param name="IdUsuario">UUID v7 do instante da operação.</param>
/// <param name="IdAutor">Conta autora.</param>
/// <param name="NomeExibicao">Nome aparado.</param>
/// <param name="Email">E-mail aparado.</param>
/// <param name="CodigoPerfil">Perfil.</param>
/// <param name="Senha">Senha provisória.</param>
/// <param name="SenhaProvisoriaAte">Vencimento da provisória.</param>
public sealed record NovaConta(
    Guid IdUsuario,
    Guid IdAutor,
    string NomeExibicao,
    string Email,
    string CodigoPerfil,
    string Senha,
    DateTimeOffset SenhaProvisoriaAte);

/// <summary>
/// Comando sobre uma conta existente, com os dados da ação.
/// </summary>
/// <param name="IdAlvo">Conta-alvo.</param>
/// <param name="IdAutor">Conta autora.</param>
/// <param name="Acao">Ação.</param>
/// <param name="NomeExibicao">Nome novo (correção), aparado.</param>
/// <param name="Email">E-mail novo (correção), aparado.</param>
/// <param name="CodigoPerfil">Perfil novo (troca).</param>
/// <param name="Motivo">Motivo (bloqueio e desativação).</param>
/// <param name="Senha">Senha provisória (reativação e redefinição).</param>
/// <param name="SenhaProvisoriaAte">Vencimento da provisória (reativação e redefinição).</param>
public sealed record ComandoConta(
    Guid IdAlvo,
    Guid IdAutor,
    AcaoConta Acao,
    string? NomeExibicao = null,
    string? Email = null,
    string? CodigoPerfil = null,
    MotivoSituacaoConta? Motivo = null,
    string? Senha = null,
    DateTimeOffset? SenhaProvisoriaAte = null);

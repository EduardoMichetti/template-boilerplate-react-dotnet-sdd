namespace Platform.Application.Access.Operations.Ports;

using Platform.Domain.Access;

/// <summary>
/// Colunas do histórico que dependem do tipo da operação, devolvidas pelo adaptador
/// para o registro de sucesso, negado ou falha.
/// </summary>
/// <param name="CodigoPerfilAnterior">Perfil anterior (só <c>TrocarPerfil</c>).</param>
/// <param name="CodigoPerfilNovo">Perfil atribuído (<c>CriarConta</c>, <c>TrocarPerfil</c>).</param>
/// <param name="MotivoSituacao">Motivo (só <c>DesativarConta</c> na CLI).</param>
public sealed record DetalheRegistroConta(
    string? CodigoPerfilAnterior = null,
    string? CodigoPerfilNovo = null,
    MotivoSituacaoConta? MotivoSituacao = null);

/// <summary>
/// Resultado da execução de uma ação de manutenção de conta.
/// </summary>
/// <param name="Sucesso">Indica se a mutação foi aplicada.</param>
/// <param name="Codigo">Código de resultado seguro (ex.: SUCESSO, USUARIO_NAO_ENCONTRADO, CONFLITO_CONCORRENTE, FALHA_INTERNA).</param>
/// <param name="Mensagem">Mensagem de diagnóstico opcional.</param>
/// <param name="Negacao"><c>true</c> quando uma regra de negócio recusou a ação (registro <c>Negado</c>, não <c>Falha</c>).</param>
/// <param name="Detalhe">Colunas do histórico próprias do tipo, quando houver.</param>
public sealed record ResultadoAcaoConta(
    bool Sucesso,
    string Codigo,
    string? Mensagem = null,
    bool Negacao = false,
    DetalheRegistroConta? Detalhe = null)
{
    /// <summary>Código de conflito concorrente real (unicidade simultânea, concorrência otimista).</summary>
    public const string CodigoConflitoConcorrente = "CONFLITO_CONCORRENTE";

    /// <summary>Código de falha inesperada que não é conflito concorrente real.</summary>
    public const string CodigoFalhaInterna = "FALHA_INTERNA";

    /// <summary>Perfil fora do catálogo efetivo.</summary>
    public const string CodigoPerfilDesconhecido = "PERFIL_DESCONHECIDO";

    /// <summary>Conta de suporte só com o perfil administrador.</summary>
    public const string CodigoSuporteExigeAdministrador = "SUPORTE_EXIGE_ADMINISTRADOR";

    /// <summary>A conta já tem o perfil pedido.</summary>
    public const string CodigoPerfilJaAplicado = "PERFIL_JA_APLICADO";

    /// <summary>A ação deixaria a empresa sem administrador ativo.</summary>
    public const string CodigoUltimoAdministrador = "ULTIMO_ADMINISTRADOR";

    /// <summary>A conta já está na situação pedida.</summary>
    public const string CodigoSituacaoJaAplicada = "SITUACAO_JA_APLICADA";

    /// <summary>Sucesso na operação.</summary>
    /// <param name="detalhe">Colunas do histórico próprias do tipo.</param>
    /// <returns>O resultado.</returns>
    public static ResultadoAcaoConta Ok(DetalheRegistroConta? detalhe = null) => new(true, "SUCESSO", Detalhe: detalhe);

    /// <summary>Conta não encontrada.</summary>
    public static ResultadoAcaoConta UsuarioNaoEncontrado() =>
        new(false, "USUARIO_NAO_ENCONTRADO", "Usuário não encontrado.");

    /// <summary>Senha fora da política configurada.</summary>
    public static ResultadoAcaoConta SenhaForaDaPolitica(string mensagem) =>
        new(false, "SENHA_FORA_DA_POLITICA", mensagem);

    /// <summary>Conflito concorrente (ConcurrencyStamp ou unicidade simultânea).</summary>
    public static ResultadoAcaoConta ConflitoConcorrente(string mensagem) =>
        new(false, CodigoConflitoConcorrente, mensagem);

    /// <summary>Email já pertence a outra conta da instalação (verificação determinística, não corrida).</summary>
    public static ResultadoAcaoConta EmailJaCadastrado() =>
        new(false, "EMAIL_JA_CADASTRADO", "Email já cadastrado.");

    /// <summary>Email ou nome de usuário recusado pelo validador do Identity.</summary>
    public static ResultadoAcaoConta EmailInvalido(string mensagem) =>
        new(false, "EMAIL_INVALIDO", mensagem);

    /// <summary>Falha inesperada que não é conflito concorrente real.</summary>
    public static ResultadoAcaoConta FalhaInterna(string mensagem) =>
        new(false, CodigoFalhaInterna, mensagem);

    /// <summary>Perfil fora do catálogo efetivo.</summary>
    public static ResultadoAcaoConta PerfilDesconhecido(string codigo) =>
        new(false, CodigoPerfilDesconhecido, $"Perfil '{codigo}' não pertence ao catálogo.", Negacao: true);

    /// <summary>Conta de suporte só com o perfil administrador.</summary>
    public static ResultadoAcaoConta SuporteExigeAdministrador(DetalheRegistroConta? detalhe = null) =>
        new(false, CodigoSuporteExigeAdministrador, "A conta de suporte precisa do perfil administrador.", true, detalhe);

    /// <summary>A conta já tem o perfil pedido.</summary>
    public static ResultadoAcaoConta PerfilJaAplicado(DetalheRegistroConta detalhe) =>
        new(false, CodigoPerfilJaAplicado, "A conta já tem esse perfil.", true, detalhe);

    /// <summary>A ação deixaria a empresa sem administrador ativo.</summary>
    public static ResultadoAcaoConta UltimoAdministrador(DetalheRegistroConta? detalhe = null) =>
        new(false, CodigoUltimoAdministrador, "A empresa ficaria sem administrador ativo.", true, detalhe);

    /// <summary>A conta já está na situação pedida.</summary>
    public static ResultadoAcaoConta SituacaoJaAplicada(DetalheRegistroConta? detalhe = null) =>
        new(false, CodigoSituacaoJaAplicada, "A conta já está nessa situação.", true, detalhe);

    /// <summary>Falha genérica com código e mensagem seguros.</summary>
    public static ResultadoAcaoConta Falha(string codigo, string mensagem) =>
        new(false, codigo, mensagem);
}

/// <summary>
/// Dados de uma conta nova criada pela CLI: senha provisória, perfil obrigatório e marca de suporte.
/// </summary>
/// <param name="IdUsuario">Id v7 pré-atribuído.</param>
/// <param name="Email">E-mail.</param>
/// <param name="NomeExibicao">Nome de exibição.</param>
/// <param name="CodigoPerfil">Perfil do catálogo efetivo.</param>
/// <param name="ContaSuporte">Conta de suporte do mantenedor.</param>
/// <param name="SenhaProvisoriaAte">Vencimento da senha provisória.</param>
public sealed record NovaContaOperador(
    Guid IdUsuario,
    string Email,
    string NomeExibicao,
    string CodigoPerfil,
    bool ContaSuporte,
    DateTimeOffset SenhaProvisoriaAte);

/// <summary>
/// Porta para operações restritas de manutenção de contas (CLI). Todas as mutações participam da transação
/// gerenciada por <see cref="IRegistroOperacoesAcesso"/>; as que podem reduzir administradores ativos pegam a
/// trava do último administrador antes de ler a conta.
/// </summary>
public interface IManutencaoContas
{
    /// <summary>
    /// Cria a conta com senha provisória e <c>PrimeiroAcessoConcluido = false</c>.
    /// </summary>
    Task<ResultadoAcaoConta> CriarContaAsync(NovaContaOperador dados, string senha, CancellationToken tokenCancelamento = default);

    /// <summary>
    /// Troca o perfil e encerra as sessões; respeita a conta de suporte e o último administrador.
    /// </summary>
    Task<ResultadoAcaoConta> TrocarPerfilAsync(Guid idUsuario, string codigoPerfil, CancellationToken tokenCancelamento = default);

    /// <summary>
    /// Desativa a conta, atualiza o SecurityStamp e revoga as sessões; respeita o último administrador.
    /// </summary>
    Task<ResultadoAcaoConta> DesativarContaAsync(
        Guid idUsuario,
        DateTimeOffset instante,
        MotivoSituacaoConta? motivo,
        CancellationToken tokenCancelamento = default);

    /// <summary>
    /// Reativa a conta com uma senha provisória nova; mantém o bloqueio administrativo e não ressuscita sessões.
    /// </summary>
    Task<ResultadoAcaoConta> ReativarContaAsync(
        Guid idUsuario,
        string senhaProvisoria,
        DateTimeOffset senhaProvisoriaAte,
        CancellationToken tokenCancelamento = default);

    /// <summary>
    /// Remove o bloqueio administrativo e o temporário (<c>LockoutEnd</c>, <c>AccessFailedCount</c>).
    /// </summary>
    Task<ResultadoAcaoConta> DesbloquearContaAsync(Guid idUsuario, DateTimeOffset instante, CancellationToken tokenCancelamento = default);

    /// <summary>
    /// Remove o lockout, grava a senha provisória, atualiza o SecurityStamp e revoga as sessões.
    /// </summary>
    Task<ResultadoAcaoConta> RedefinirSenhaAsync(
        Guid idUsuario,
        string novaSenha,
        DateTimeOffset senhaProvisoriaAte,
        CancellationToken tokenCancelamento = default);

    /// <summary>
    /// Revoga todas as sessões ativas da conta e atualiza o SecurityStamp.
    /// </summary>
    Task<ResultadoAcaoConta> RevogarSessoesAsync(Guid idUsuario, CancellationToken tokenCancelamento = default);
}

namespace Platform.Application.Access.Ports;

using Platform.Domain.Access;

/// <summary>
/// Referência à sessão autenticada da requisição corrente, com a <c>Versao</c> lida na autenticação
/// (token esperado na troca atômica do login e na revogação do logout).
/// </summary>
/// <param name="IdSessao">Sessão do cookie recebido.</param>
/// <param name="IdUsuario">Conta dona da sessão.</param>
/// <param name="Versao">Versão lida na autenticação.</param>
/// <param name="TetoAbsolutoEm">Teto absoluto gravado na emissão.</param>
/// <param name="JanelaInatividadeMinutos">Janela de inatividade gravada na emissão.</param>
/// <param name="UltimoUsoEm">Último uso registrado, lido na autenticação.</param>
/// <param name="CodigoPerfil">Perfil da conta lido na mesma consulta da autenticação.</param>
/// <param name="SenhaProvisoriaAte">Vencimento da senha provisória; nulo quando a senha é definitiva.</param>
public sealed record SessaoCorrente(
    Guid IdSessao,
    Guid IdUsuario,
    long Versao,
    DateTimeOffset TetoAbsolutoEm,
    int JanelaInatividadeMinutos,
    DateTimeOffset UltimoUsoEm,
    string? CodigoPerfil = null,
    DateTimeOffset? SenhaProvisoriaAte = null);

/// <summary>
/// Dados da nova sessão montados pelo caso de uso de login antes da troca atômica.
/// </summary>
/// <param name="IdSessao">UUID v7 do <c>InstanteOperacao</c>.</param>
/// <param name="IdUsuario">Conta com credencial verificada.</param>
/// <param name="EpocaAcesso">Geração vigente no marcador.</param>
/// <param name="TetoAbsolutoEm"><c>InstanteOperacao + Sessao:TetoAbsolutoMinutos</c>.</param>
/// <param name="JanelaInatividadeMinutos"><c>Sessao:InatividadeMinutos</c> vigente na emissão.</param>
/// <param name="TicketProtegido">Ticket nativo protegido por Data Protection.</param>
public sealed record NovaSessao(Guid IdSessao, Guid IdUsuario, Guid EpocaAcesso, DateTimeOffset TetoAbsolutoEm, int JanelaInatividadeMinutos, byte[] TicketProtegido);

/// <summary>
/// Sessão emitida e confirmada no banco (commit antes do retorno).
/// </summary>
/// <param name="IdSessao">Sessão criada.</param>
/// <param name="IdUsuario">Conta dona da sessão.</param>
/// <param name="IdTenant">Tenant da instalação.</param>
/// <param name="EpocaAcesso">Geração gravada na sessão.</param>
/// <param name="TetoAbsolutoEm">Teto absoluto gravado.</param>
/// <param name="JanelaInatividadeMinutos">Janela de inatividade gravada.</param>
public sealed record SessaoEmitida(Guid IdSessao, Guid IdUsuario, Guid IdTenant, Guid EpocaAcesso, DateTimeOffset TetoAbsolutoEm, int JanelaInatividadeMinutos);

/// <summary>
/// Dados que compõem o ticket persistido: só referências e o carimbo de segurança, sem concessões.
/// </summary>
/// <param name="IdSessao">Sessão.</param>
/// <param name="IdUsuario">Conta.</param>
/// <param name="IdTenant">Tenant da instalação.</param>
/// <param name="EpocaAcesso">Geração do marcador na emissão.</param>
/// <param name="CarimboSeguranca">SecurityStamp vigente na emissão.</param>
/// <param name="EmitidaEm">Instante da emissão.</param>
/// <param name="TetoAbsolutoEm">Teto absoluto.</param>
public sealed record DadosTicketSessao(
    Guid IdSessao,
    Guid IdUsuario,
    Guid IdTenant,
    Guid EpocaAcesso,
    string CarimboSeguranca,
    DateTimeOffset EmitidaEm,
    DateTimeOffset TetoAbsolutoEm);

/// <summary>
/// Estado persistido de uma sessão e da conta dona, lido do banco a cada operação.
/// </summary>
/// <param name="IdSessao">Sessão.</param>
/// <param name="IdUsuario">Conta.</param>
/// <param name="EpocaAcesso">Geração gravada na sessão.</param>
/// <param name="TetoAbsolutoEm">Teto absoluto gravado.</param>
/// <param name="JanelaInatividadeMinutos">Janela de inatividade gravada.</param>
/// <param name="UltimoUsoEm">Último uso registrado.</param>
/// <param name="RevogadaEm">Instante da revogação, quando revogada.</param>
/// <param name="Versao">Token de concorrência.</param>
/// <param name="TicketProtegido">Ticket protegido (nulo após revogação).</param>
/// <param name="ContaAtiva">Conta habilitada.</param>
/// <param name="BloqueioAte">Fim do lockout, quando houver.</param>
/// <param name="BloqueioHabilitado">Lockout habilitado na conta.</param>
/// <param name="CarimboSeguranca">SecurityStamp atual da conta.</param>
public sealed record EstadoSessaoPersistida(
    Guid IdSessao,
    Guid IdUsuario,
    Guid EpocaAcesso,
    DateTimeOffset TetoAbsolutoEm,
    int JanelaInatividadeMinutos,
    DateTimeOffset UltimoUsoEm,
    DateTimeOffset? RevogadaEm,
    long Versao,
    byte[]? TicketProtegido,
    bool ContaAtiva,
    DateTimeOffset? BloqueioAte,
    bool BloqueioHabilitado,
    string? CarimboSeguranca,
    DateTimeOffset? BloqueadaEm,
    string CodigoPerfil,
    DateTimeOffset? SenhaProvisoriaAte);

/// <summary>
/// Identidade corrente devolvida por <c>GET /api/v1/me</c>.
/// </summary>
/// <param name="IdUsuario">Conta.</param>
/// <param name="IdTenant">Tenant da instalação.</param>
/// <param name="Email">Email da conta (dado pessoal).</param>
/// <param name="NomeExibicao">Nome de exibição (dado pessoal).</param>
/// <param name="SessaoExpiraEm">Teto absoluto da sessão corrente (a expiração por inatividade não é exposta).</param>
/// <param name="SessaoJanelaInatividadeMinutos">Janela de inatividade da sessão corrente.</param>
/// <param name="CodigoPerfil">Perfil da conta.</param>
/// <param name="NomePerfil">Nome pt-BR do perfil; o próprio código quando fora do catálogo efetivo.</param>
/// <param name="PreferenciaTema">Tema escolhido pela conta.</param>
/// <param name="SituacaoSenha">Situação da senha no instante da operação.</param>
public sealed record IdentidadeAtual(
    Guid IdUsuario,
    Guid IdTenant,
    string Email,
    string NomeExibicao,
    DateTimeOffset SessaoExpiraEm,
    int SessaoJanelaInatividadeMinutos,
    string CodigoPerfil,
    string NomePerfil,
    PreferenciaTema PreferenciaTema,
    SituacaoSenha SituacaoSenha)
{
    /// <summary>
    /// Monta a identidade da conta lida agora, para a sessão corrente.
    /// </summary>
    /// <param name="conta">Conta lida no banco.</param>
    /// <param name="idTenant">Tenant da instalação.</param>
    /// <param name="sessao">Sessão corrente.</param>
    /// <param name="perfis">Catálogo efetivo de perfis.</param>
    /// <param name="agora">Instante da operação.</param>
    /// <returns>Identidade.</returns>
    public static IdentidadeAtual De(DadosContaAcesso conta, Guid idTenant, SessaoCorrente sessao, ICatalogoPerfis perfis, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(conta);
        ArgumentNullException.ThrowIfNull(sessao);
        ArgumentNullException.ThrowIfNull(perfis);
        string nomePerfil = perfis.Perfis.FirstOrDefault(p => string.Equals(p.Codigo, conta.CodigoPerfil, StringComparison.Ordinal))?.Nome
            ?? conta.CodigoPerfil;
        return new IdentidadeAtual(
            conta.IdUsuario,
            idTenant,
            conta.Email,
            conta.NomeExibicao,
            sessao.TetoAbsolutoEm,
            sessao.JanelaInatividadeMinutos,
            conta.CodigoPerfil,
            nomePerfil,
            conta.PreferenciaTema,
            RegrasSenhaProvisoria.Situacao(conta.SenhaProvisoriaAte, agora));
    }
}

/// <summary>
/// Contexto de acesso devolvido por <c>GET /api/v1/context</c>.
/// </summary>
/// <param name="Usuario">Identidade corrente.</param>
/// <param name="IdTenant">Tenant da instalação.</param>
/// <param name="NomeExibicaoTenant">Nome de apresentação da instalação.</param>
/// <param name="Permissoes">Concessões vigentes lidas agora no banco e presentes no catálogo efetivo, ordenadas por código.</param>
/// <param name="Modulos">Módulos compostos com seus contratos, ordenados por id (lista vazia sem módulos).</param>
/// <param name="DetalhesPermissoes">Mesma lista de <paramref name="Permissoes"/>, com a descrição pt-BR declarada.</param>
public sealed record ContextoAcesso(
    IdentidadeAtual Usuario,
    Guid IdTenant,
    string NomeExibicaoTenant,
    IReadOnlyList<string> Permissoes,
    IReadOnlyList<ModuloComposto> Modulos,
    IReadOnlyList<Platform.Domain.Access.DefinicaoPermissao> DetalhesPermissoes);

/// <summary>
/// Leitura da conta e das concessões vigentes, sem cache.
/// </summary>
/// <param name="IdUsuario">Conta.</param>
/// <param name="Email">Email.</param>
/// <param name="NomeExibicao">Nome de exibição.</param>
/// <param name="Permissoes">Permissões do perfil no catálogo efetivo (vazio para perfil desconhecido).</param>
/// <param name="CodigoPerfil">Perfil gravado na conta.</param>
/// <param name="PreferenciaTema">Tema escolhido pela conta.</param>
/// <param name="SenhaProvisoriaAte">Vencimento da senha provisória; nulo quando definitiva.</param>
public sealed record DadosContaAcesso(
    Guid IdUsuario,
    string Email,
    string NomeExibicao,
    IReadOnlyList<string> Permissoes,
    string CodigoPerfil,
    PreferenciaTema PreferenciaTema,
    DateTimeOffset? SenhaProvisoriaAte);

/// <summary>
/// Resultado tipado da verificação de credenciais, sem revelar o motivo ao consumidor.
/// </summary>
/// <param name="Valida">Credencial válida para conta ativa e não bloqueada.</param>
/// <param name="IdUsuario">Conta verificada (vazio quando inválida).</param>
/// <param name="CarimboSeguranca">SecurityStamp vigente (nulo quando inválida).</param>
public sealed record ResultadoCredenciais(bool Valida, Guid IdUsuario, string? CarimboSeguranca, bool SenhaProvisoriaVencida = false)
{
    /// <summary>
    /// Senha provisória correta, mas vencida: sem sessão e sem contar falha.
    /// </summary>
    public static ResultadoCredenciais ProvisoriaVencida { get; } = new(false, Guid.Empty, null, true);

    /// <summary>
    /// Resultado genérico de credencial inválida.
    /// </summary>
    public static ResultadoCredenciais Invalida { get; } = new(false, Guid.Empty, null);
}

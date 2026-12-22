namespace Platform.Application.Access.Accounts;

using Platform.Application.Access.Ports;
using Platform.Domain.Access;

/// <summary>
/// Ordem da lista de contas; o desempate é sempre o <c>IdUsuario</c>.
/// </summary>
public enum OrdemContas
{
    /// <summary>Nome de exibição crescente.</summary>
    Nome = 0,

    /// <summary>Último acesso crescente, sem registro primeiro (quem nunca entrou ou não tem registro).</summary>
    UltimoAcesso = 1
}

/// <summary>
/// Filtros e página da lista de contas, com os padrões aplicados.
/// </summary>
/// <param name="Busca">Trecho do nome ou do e-mail, já aparado.</param>
/// <param name="Situacao">Situação derivada.</param>
/// <param name="CodigoPerfil">Perfil.</param>
/// <param name="UltimoAcesso">Filtro de último acesso.</param>
/// <param name="Ordem">Ordem.</param>
/// <param name="Pagina">Página a partir de 1.</param>
/// <param name="TamanhoPagina">Itens por página.</param>
public sealed record FiltroContas(
    string? Busca,
    SituacaoConta? Situacao,
    string? CodigoPerfil,
    FiltroUltimoAcesso? UltimoAcesso,
    OrdemContas Ordem,
    int Pagina,
    int TamanhoPagina);

/// <summary>
/// Dados persistidos de uma conta que a lista, o detalhe e as regras usam. As derivações dependem do instante.
/// </summary>
/// <param name="IdUsuario">Conta.</param>
/// <param name="NomeExibicao">Nome de exibição.</param>
/// <param name="Email">E-mail de acesso.</param>
/// <param name="CodigoPerfil">Perfil atual.</param>
/// <param name="ContaSuporte">Conta de suporte.</param>
/// <param name="PrimeiroAcessoConcluido">Já trocou a senha provisória da criação.</param>
/// <param name="SenhaProvisoriaAte">Vencimento da senha provisória.</param>
/// <param name="UltimoAcessoEm">Último acesso registrado.</param>
/// <param name="BloqueadaEm">Bloqueio administrativo.</param>
/// <param name="MotivoBloqueio">Motivo do bloqueio administrativo.</param>
/// <param name="DesativadaEm">Desativação.</param>
/// <param name="MotivoDesativacao">Motivo da desativação.</param>
/// <param name="FimBloqueioTemporario">Fim do bloqueio temporário por tentativas (vigente ou não).</param>
/// <param name="CriadoEm">Criação.</param>
/// <param name="AlteradoEm">Última alteração.</param>
public sealed record DadosConta(
    Guid IdUsuario,
    string NomeExibicao,
    string Email,
    string CodigoPerfil,
    bool ContaSuporte,
    bool PrimeiroAcessoConcluido,
    DateTimeOffset? SenhaProvisoriaAte,
    DateTimeOffset? UltimoAcessoEm,
    DateTimeOffset? BloqueadaEm,
    MotivoSituacaoConta? MotivoBloqueio,
    DateTimeOffset? DesativadaEm,
    MotivoSituacaoConta? MotivoDesativacao,
    DateTimeOffset? FimBloqueioTemporario,
    DateTimeOffset CriadoEm,
    DateTimeOffset? AlteradoEm)
{
    /// <summary>
    /// Estado que as regras das ações consideram, no instante informado.
    /// </summary>
    /// <param name="agora">Instante atual.</param>
    /// <returns>Alvo das regras.</returns>
    public AlvoAcaoConta ComoAlvo(DateTimeOffset agora) =>
        new(
            IdUsuario,
            CodigoPerfil,
            ContaSuporte,
            DesativadaEm is not null,
            BloqueadaEm is not null,
            EstadoConta.BloqueioTemporarioAte(FimBloqueioTemporario, agora) is not null,
            PrimeiroAcessoConcluido);
}

/// <summary>
/// Página da lista de contas.
/// </summary>
/// <param name="Itens">Contas da página.</param>
/// <param name="TotalItens">Total que atende aos filtros.</param>
public sealed record PaginaDadosContas(IReadOnlyList<DadosConta> Itens, int TotalItens);

/// <summary>
/// Conta apresentada pela API (<c>AccountSummary</c> e <c>AccountDetail</c>), com as derivações do instante.
/// </summary>
/// <param name="Dados">Dados persistidos.</param>
/// <param name="NomePerfil">Nome pt-BR do perfil; o código quando fora do catálogo efetivo.</param>
/// <param name="Situacao">Situação derivada.</param>
/// <param name="BloqueioTemporarioAte">Fim do bloqueio temporário vigente.</param>
/// <param name="SituacaoSenha">Situação da senha.</param>
/// <param name="EstadoUltimoAcesso">Estado do último acesso.</param>
/// <param name="AcoesDisponiveis">Ações da conta autora sobre esta conta (vazia na lista).</param>
public sealed record ContaApresentada(
    DadosConta Dados,
    string NomePerfil,
    SituacaoConta Situacao,
    DateTimeOffset? BloqueioTemporarioAte,
    SituacaoSenha SituacaoSenha,
    EstadoUltimoAcesso EstadoUltimoAcesso,
    IReadOnlyList<AcaoConta> AcoesDisponiveis);

/// <summary>
/// Página apresentada da lista de contas.
/// </summary>
/// <param name="Itens">Contas.</param>
/// <param name="Pagina">Página pedida.</param>
/// <param name="TamanhoPagina">Itens por página.</param>
/// <param name="TotalItens">Total que atende aos filtros.</param>
/// <param name="TotalPaginas">Total de páginas (0 quando não há itens).</param>
public sealed record PaginaContas(IReadOnlyList<ContaApresentada> Itens, int Pagina, int TamanhoPagina, int TotalItens, int TotalPaginas);

/// <summary>
/// Monta a conta apresentada: nome do perfil, derivações do instante e, no detalhe, as ações disponíveis.
/// </summary>
/// <param name="perfis">Catálogo efetivo de perfis.</param>
/// <param name="regras">Regras das ações.</param>
public sealed class ApresentacaoConta(ICatalogoPerfis perfis, RegrasAcoesConta regras)
{
    /// <summary>
    /// Apresenta a conta.
    /// </summary>
    /// <param name="dados">Dados persistidos.</param>
    /// <param name="agora">Instante atual.</param>
    /// <param name="autor">Conta autora, quando as ações disponíveis entram (detalhe e comandos).</param>
    /// <returns>Conta apresentada.</returns>
    public ContaApresentada Apresentar(DadosConta dados, DateTimeOffset agora, AutorAcaoConta? autor = null)
    {
        ArgumentNullException.ThrowIfNull(dados);
        string nomePerfil = perfis.Perfis.FirstOrDefault(p => string.Equals(p.Codigo, dados.CodigoPerfil, StringComparison.Ordinal))?.Nome
            ?? dados.CodigoPerfil;
        return new ContaApresentada(
            dados,
            nomePerfil,
            EstadoConta.Situacao(dados.DesativadaEm, dados.BloqueadaEm, dados.FimBloqueioTemporario, agora),
            EstadoConta.BloqueioTemporarioAte(dados.FimBloqueioTemporario, agora),
            RegrasSenhaProvisoria.Situacao(dados.SenhaProvisoriaAte, agora),
            EstadoConta.UltimoAcesso(dados.UltimoAcessoEm, dados.PrimeiroAcessoConcluido),
            autor is null ? [] : regras.AcoesDisponiveis(autor, dados.ComoAlvo(agora)));
    }
}

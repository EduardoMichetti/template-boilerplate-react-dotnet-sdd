namespace Platform.Application.Access.Accounts;

using Microsoft.Extensions.Options;
using Platform.Application.Access.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Domain.Access;
using Platform.Domain.Identifiers;
using Platform.Domain.Results;

/// <summary>
/// <c>PUT /api/v1/me/password</c>: troca a própria senha e emite a sessão nova pelo mesmo caminho
/// do login (inatividade e teto novos). O formato já foi validado; a autoria é a própria conta.
/// </summary>
/// <param name="instalacao">Configuração da instalação.</param>
/// <param name="opcoesSessao">Prazos de sessão vigentes.</param>
/// <param name="contexto">Instante da operação.</param>
/// <param name="registroUsuario">Autoria verificada da gravação.</param>
/// <param name="sessoes">Época vigente.</param>
/// <param name="protetor">Proteção do ticket.</param>
/// <param name="repositorio">Gravação da própria conta.</param>
public sealed class CasoUsoTrocarPropriaSenha(
    IOptions<OpcoesInstalacaoTenant> instalacao,
    IOptions<OpcoesSessao> opcoesSessao,
    IContextoOperacao contexto,
    IRegistroUsuarioVerificado registroUsuario,
    IRepositorioSessoes sessoes,
    IProtetorTicketSessao protetor,
    IRepositorioMinhaConta repositorio)
{
    /// <summary>
    /// Executa a troca.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="requisicao">Senhas atual e nova.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Sessão nova ou erro esperado.</returns>
    public async Task<Resultado<SessaoEmitida>> ExecutarAsync(
        SessaoCorrente atual,
        RequisicaoTrocarPropriaSenha requisicao,
        CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(atual);
        ArgumentNullException.ThrowIfNull(requisicao);
        registroUsuario.DefinirUsuarioVerificado(atual.IdUsuario);

        DateTimeOffset emitidaEm = contexto.InstanteOperacao;
        OpcoesSessao config = opcoesSessao.Value;
        DateTimeOffset tetoAbsolutoEm = emitidaEm.AddMinutes(config.TetoAbsolutoMinutos);
        Guid idSessao = IdentificadorV7.Gerar(emitidaEm);
        Guid epoca = await sessoes.ObterEpocaAcessoAsync(tokenCancelamento);
        Guid idTenant = instalacao.Value.IdTenant;

        SessaoPendente nova = new(
            idSessao,
            epoca,
            tetoAbsolutoEm,
            config.InatividadeMinutos,
            carimbo => protetor.Proteger(new DadosTicketSessao(idSessao, atual.IdUsuario, idTenant, epoca, carimbo, emitidaEm, tetoAbsolutoEm)));

        return await repositorio.TrocarSenhaAsync(
            new TrocaPropriaSenha(atual, requisicao.SenhaAtual, requisicao.NovaSenha, nova),
            tokenCancelamento);
    }
}

/// <summary>
/// <c>PATCH /api/v1/me</c>: corrige o próprio nome; o e-mail não é alterável.
/// </summary>
/// <param name="registroUsuario">Autoria verificada da gravação.</param>
/// <param name="repositorio">Gravação da própria conta.</param>
public sealed class CasoUsoAtualizarMinhaConta(IRegistroUsuarioVerificado registroUsuario, IRepositorioMinhaConta repositorio)
{
    /// <summary>
    /// Grava o nome aparado.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="requisicao">Nome novo.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Sucesso ou erro esperado.</returns>
    public Task<Resultado> ExecutarAsync(SessaoCorrente atual, RequisicaoAtualizarMinhaConta requisicao, CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(atual);
        ArgumentNullException.ThrowIfNull(requisicao);
        registroUsuario.DefinirUsuarioVerificado(atual.IdUsuario);
        return repositorio.CorrigirNomeAsync(atual.IdUsuario, requisicao.NomeExibicao.Trim(), tokenCancelamento);
    }
}

/// <summary>
/// <c>PUT /api/v1/me/theme</c>: grava o tema, sem histórico.
/// </summary>
/// <param name="registroUsuario">Autoria verificada da gravação.</param>
/// <param name="repositorio">Gravação da própria conta.</param>
public sealed class CasoUsoAtualizarPreferenciaTema(IRegistroUsuarioVerificado registroUsuario, IRepositorioMinhaConta repositorio)
{
    /// <summary>
    /// Grava o tema.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="requisicao">Tema no valor do contrato (já validado).</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Sucesso ou erro esperado.</returns>
    public Task<Resultado> ExecutarAsync(SessaoCorrente atual, RequisicaoPreferenciaTema requisicao, CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(atual);
        ArgumentNullException.ThrowIfNull(requisicao);
        if (!ValoresContratoConta.TentarLerPreferenciaTema(requisicao.Tema, out PreferenciaTema tema))
        {
            throw new ArgumentException("Tema fora do contrato chegou ao caso de uso sem validação.", nameof(requisicao));
        }

        registroUsuario.DefinirUsuarioVerificado(atual.IdUsuario);
        return repositorio.GravarTemaAsync(atual.IdUsuario, tema, tokenCancelamento);
    }
}

/// <summary>
/// <c>GET /api/v1/profiles</c>: perfis do catálogo efetivo, na ordem de declaração, com as
/// permissões efetivas ordenadas e <c>Atribuivel</c> falso quando o perfil tem permissão que o autor não tem.
/// </summary>
/// <param name="perfis">Catálogo efetivo de perfis.</param>
/// <param name="permissoes">Descrições das permissões.</param>
/// <param name="consulta">Leitura da conta autora.</param>
public sealed class CasoUsoListarPerfis(ICatalogoPerfis perfis, ICatalogoPermissoes permissoes, IConsultaContextoAcesso consulta)
{
    /// <summary>
    /// Lista os perfis para a conta autenticada.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Perfis ou <c>AUTH_REQUIRED</c> quando a conta sumiu.</returns>
    public async Task<Resultado<IReadOnlyList<PerfilListado>>> ExecutarAsync(SessaoCorrente atual, CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(atual);
        DadosContaAcesso? autor = await consulta.ObterContaAsync(atual.IdUsuario, tokenCancelamento);
        if (autor is null)
        {
            return ErrosAcesso.AutenticacaoNecessaria;
        }

        List<PerfilListado> lista = [];
        foreach (PerfilEfetivo perfil in perfis.Perfis)
        {
            DefinicaoPermissao[] detalhes = perfil.Permissoes
                .Order(StringComparer.Ordinal)
                .Select(c => new DefinicaoPermissao(c, permissoes.ObterDescricao(c) ?? c))
                .ToArray();
            lista.Add(new PerfilListado(perfil.Codigo, perfil.Nome, detalhes, perfis.ContemConjunto(autor.CodigoPerfil, perfil.Codigo)));
        }

        return lista;
    }
}

/// <summary>
/// Perfil listado para a conta autenticada (<c>Profile</c> do contrato).
/// </summary>
/// <param name="Codigo">Código estável.</param>
/// <param name="Nome">Nome pt-BR.</param>
/// <param name="Permissoes">Permissões efetivas, ordenadas por código.</param>
/// <param name="Atribuivel">Falso quando o perfil contém permissão que o autor não tem.</param>
public sealed record PerfilListado(string Codigo, string Nome, IReadOnlyList<DefinicaoPermissao> Permissoes, bool Atribuivel);

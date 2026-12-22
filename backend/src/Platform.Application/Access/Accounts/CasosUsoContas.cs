namespace Platform.Application.Access.Accounts;

using Platform.Application.Access.Ports;
using Platform.Application.Auditing;
using Platform.Domain.Access;
using Platform.Domain.Identifiers;
using Platform.Domain.Results;

/// <summary>
/// Passos comuns das operações de contas: lê a conta autora (perfil vigente), fixa a autoria verificada da
/// gravação e apresenta a conta com as ações disponíveis no instante da operação.
/// </summary>
/// <param name="consulta">Leitura da conta autora.</param>
/// <param name="registroUsuario">Autoria verificada das gravações.</param>
/// <param name="contexto">Instante e id da operação.</param>
/// <param name="regras">Regras das ações.</param>
/// <param name="apresentacao">Apresentação da conta.</param>
/// <param name="repositorio">Contas.</param>
public sealed class OperacaoContas(
    IConsultaContextoAcesso consulta,
    IRegistroUsuarioVerificado registroUsuario,
    IContextoOperacao contexto,
    RegrasAcoesConta regras,
    ApresentacaoConta apresentacao,
    IRepositorioContas repositorio)
{
    /// <summary>Instante da operação.</summary>
    public DateTimeOffset Agora => contexto.InstanteOperacao;

    /// <summary>Regras das ações.</summary>
    public RegrasAcoesConta Regras => regras;

    /// <summary>Contas.</summary>
    public IRepositorioContas Repositorio => repositorio;

    /// <summary>
    /// Lê a conta autora; <c>null</c> quando ela sumiu (a rota responde como sessão inválida).
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Autor, ou <c>null</c>.</returns>
    public async Task<AutorAcaoConta?> AutorAsync(SessaoCorrente atual, CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(atual);
        DadosContaAcesso? conta = await consulta.ObterContaAsync(atual.IdUsuario, tokenCancelamento);
        if (conta is null)
        {
            return null;
        }

        registroUsuario.DefinirUsuarioVerificado(atual.IdUsuario);
        return new AutorAcaoConta(conta.IdUsuario, conta.CodigoPerfil);
    }

    /// <summary>
    /// Apresenta a conta com as ações disponíveis para o autor.
    /// </summary>
    /// <param name="dados">Dados.</param>
    /// <param name="autor">Autor.</param>
    /// <returns>Conta apresentada.</returns>
    public ContaApresentada Detalhe(DadosConta dados, AutorAcaoConta autor) => apresentacao.Apresentar(dados, Agora, autor);

    /// <summary>
    /// Apresenta a conta sem ações (item da lista).
    /// </summary>
    /// <param name="dados">Dados.</param>
    /// <returns>Conta apresentada.</returns>
    public ContaApresentada Resumo(DadosConta dados) => apresentacao.Apresentar(dados, Agora);

    /// <summary>
    /// Executa um comando com as regras da ação e apresenta o resultado.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="montar">Monta o comando a partir do autor.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Conta depois da ação, ou o erro esperado.</returns>
    public async Task<Resultado<ContaApresentada>> ComandoAsync(
        SessaoCorrente atual,
        Func<AutorAcaoConta, ComandoConta> montar,
        CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(montar);
        if (await AutorAsync(atual, tokenCancelamento) is not { } autor)
        {
            return ErrosAcesso.AutenticacaoNecessaria;
        }

        ComandoConta comando = montar(autor);
        Resultado<DadosConta> resultado = await repositorio.ExecutarAsync(
            comando,
            dados => regras.Verificar(autor, dados.ComoAlvo(Agora), comando.Acao, comando.CodigoPerfil),
            tokenCancelamento);
        return resultado.EhSucesso ? Detalhe(resultado.Valor, autor) : resultado.Erro!;
    }
}

/// <summary>
/// <c>GET /api/v1/accounts</c>: lista paginada com filtros, sem ações por item.
/// </summary>
/// <param name="operacao">Passos comuns.</param>
public sealed class CasoUsoContasListar(OperacaoContas operacao)
{
    /// <summary>
    /// Lista as contas.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="requisicao">Parâmetros já validados.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Página, ou <c>AUTH_REQUIRED</c> quando a conta autora sumiu.</returns>
    public async Task<Resultado<PaginaContas>> ExecutarAsync(SessaoCorrente atual, RequisicaoListarContas requisicao, CancellationToken tokenCancelamento)
    {
        if (await operacao.AutorAsync(atual, tokenCancelamento) is null)
        {
            return ErrosAcesso.AutenticacaoNecessaria;
        }

        FiltroContas filtro = ParametrosListaContas.ParaFiltro(requisicao);
        PaginaDadosContas pagina = await operacao.Repositorio.ListarAsync(filtro, operacao.Agora, tokenCancelamento);
        int totalPaginas = (int)Math.Ceiling(pagina.TotalItens / (double)filtro.TamanhoPagina);
        return new PaginaContas(
            [.. pagina.Itens.Select(operacao.Resumo)],
            filtro.Pagina,
            filtro.TamanhoPagina,
            pagina.TotalItens,
            totalPaginas);
    }
}

/// <summary>
/// <c>GET /api/v1/accounts/{id}</c>: detalhe com as ações disponíveis.
/// </summary>
/// <param name="operacao">Passos comuns.</param>
public sealed class CasoUsoContaConsultar(OperacaoContas operacao)
{
    /// <summary>
    /// Consulta a conta.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="idUsuario">Conta.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Detalhe, <c>CONTA_NAO_ENCONTRADA</c> ou <c>AUTH_REQUIRED</c>.</returns>
    public async Task<Resultado<ContaApresentada>> ExecutarAsync(SessaoCorrente atual, Guid idUsuario, CancellationToken tokenCancelamento)
    {
        if (await operacao.AutorAsync(atual, tokenCancelamento) is not { } autor)
        {
            return ErrosAcesso.AutenticacaoNecessaria;
        }

        DadosConta? dados = await operacao.Repositorio.ConsultarAsync(idUsuario, tokenCancelamento);
        return dados is null ? ErrosConta.NaoEncontrada : operacao.Detalhe(dados, autor);
    }
}

/// <summary>
/// <c>POST /api/v1/accounts</c>: conta nova com senha provisória de
/// <see cref="RegrasSenhaProvisoria.Validade"/>; escalada antes de perfil desconhecido.
/// </summary>
/// <param name="operacao">Passos comuns.</param>
public sealed class CasoUsoContaCriar(OperacaoContas operacao)
{
    /// <summary>
    /// Cria a conta.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="requisicao">Dados já validados.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A conta criada, ou o erro esperado.</returns>
    public async Task<Resultado<ContaApresentada>> ExecutarAsync(SessaoCorrente atual, RequisicaoCriarConta requisicao, CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(requisicao);
        if (await operacao.AutorAsync(atual, tokenCancelamento) is not { } autor)
        {
            return ErrosAcesso.AutenticacaoNecessaria;
        }

        if (operacao.Regras.VerificarCriacao(autor, requisicao.Perfil) is { } recusa)
        {
            return recusa;
        }

        NovaConta nova = new(
            IdentificadorV7.Gerar(operacao.Agora),
            autor.IdUsuario,
            requisicao.NomeExibicao.Trim(),
            requisicao.Email.Trim(),
            requisicao.Perfil,
            requisicao.Senha,
            operacao.Agora.Add(RegrasSenhaProvisoria.Validade));
        Resultado<DadosConta> criada = await operacao.Repositorio.CriarAsync(nova, tokenCancelamento);
        return criada.EhSucesso ? operacao.Detalhe(criada.Valor, autor) : criada.Erro!;
    }
}

/// <summary>
/// <c>PATCH /api/v1/accounts/{id}</c>: corrige nome e/ou e-mail antes do primeiro acesso.
/// </summary>
/// <param name="operacao">Passos comuns.</param>
public sealed class CasoUsoContaCorrigir(OperacaoContas operacao)
{
    /// <summary>
    /// Corrige os dados.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="idUsuario">Conta-alvo.</param>
    /// <param name="requisicao">Campos já validados.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A conta corrigida, ou o erro esperado.</returns>
    public Task<Resultado<ContaApresentada>> ExecutarAsync(
        SessaoCorrente atual,
        Guid idUsuario,
        RequisicaoCorrigirConta requisicao,
        CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(requisicao);
        return operacao.ComandoAsync(
            atual,
            autor => new ComandoConta(idUsuario, autor.IdUsuario, AcaoConta.CorrigirDados, NomeExibicao: requisicao.NomeExibicao?.Trim(), Email: requisicao.Email?.Trim()),
            tokenCancelamento);
    }
}

/// <summary>
/// <c>POST /api/v1/accounts/{id}/change-profile</c>: troca o perfil e encerra as sessões.
/// </summary>
/// <param name="operacao">Passos comuns.</param>
public sealed class CasoUsoContaTrocarPerfil(OperacaoContas operacao)
{
    /// <summary>
    /// Troca o perfil.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="idUsuario">Conta-alvo.</param>
    /// <param name="requisicao">Perfil novo, já no formato.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A conta, ou o erro esperado.</returns>
    public Task<Resultado<ContaApresentada>> ExecutarAsync(
        SessaoCorrente atual,
        Guid idUsuario,
        RequisicaoTrocarPerfilConta requisicao,
        CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(requisicao);
        return operacao.ComandoAsync(
            atual,
            autor => new ComandoConta(idUsuario, autor.IdUsuario, AcaoConta.TrocarPerfil, CodigoPerfil: requisicao.Perfil),
            tokenCancelamento);
    }
}

/// <summary>
/// <c>POST /api/v1/accounts/{id}/block</c>: bloqueio administrativo com motivo; encerra as sessões.
/// </summary>
/// <param name="operacao">Passos comuns.</param>
public sealed class CasoUsoContaBloquear(OperacaoContas operacao)
{
    /// <summary>
    /// Bloqueia a conta.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="idUsuario">Conta-alvo.</param>
    /// <param name="requisicao">Motivo, já no contrato.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A conta, ou o erro esperado.</returns>
    public Task<Resultado<ContaApresentada>> ExecutarAsync(
        SessaoCorrente atual,
        Guid idUsuario,
        RequisicaoMotivoSituacaoConta requisicao,
        CancellationToken tokenCancelamento)
    {
        MotivoSituacaoConta motivo = Motivo.Ler(requisicao);
        return operacao.ComandoAsync(
            atual,
            autor => new ComandoConta(idUsuario, autor.IdUsuario, AcaoConta.Bloquear, Motivo: motivo),
            tokenCancelamento);
    }
}

/// <summary>
/// <c>POST /api/v1/accounts/{id}/unblock</c>: retira o bloqueio administrativo e o temporário.
/// </summary>
/// <param name="operacao">Passos comuns.</param>
public sealed class CasoUsoContaDesbloquear(OperacaoContas operacao)
{
    /// <summary>
    /// Desbloqueia a conta.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="idUsuario">Conta-alvo.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A conta, ou o erro esperado.</returns>
    public Task<Resultado<ContaApresentada>> ExecutarAsync(SessaoCorrente atual, Guid idUsuario, CancellationToken tokenCancelamento) =>
        operacao.ComandoAsync(atual, autor => new ComandoConta(idUsuario, autor.IdUsuario, AcaoConta.Desbloquear), tokenCancelamento);
}

/// <summary>
/// <c>POST /api/v1/accounts/{id}/deactivate</c>: desativa com motivo; encerra as sessões.
/// </summary>
/// <param name="operacao">Passos comuns.</param>
public sealed class CasoUsoContaDesativar(OperacaoContas operacao)
{
    /// <summary>
    /// Desativa a conta.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="idUsuario">Conta-alvo.</param>
    /// <param name="requisicao">Motivo, já no contrato.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A conta, ou o erro esperado.</returns>
    public Task<Resultado<ContaApresentada>> ExecutarAsync(
        SessaoCorrente atual,
        Guid idUsuario,
        RequisicaoMotivoSituacaoConta requisicao,
        CancellationToken tokenCancelamento)
    {
        MotivoSituacaoConta motivo = Motivo.Ler(requisicao);
        return operacao.ComandoAsync(
            atual,
            autor => new ComandoConta(idUsuario, autor.IdUsuario, AcaoConta.Desativar, Motivo: motivo),
            tokenCancelamento);
    }
}

/// <summary>
/// <c>POST /api/v1/accounts/{id}/reactivate</c>: reativa com senha provisória nova; mantém o bloqueio
/// administrativo.
/// </summary>
/// <param name="operacao">Passos comuns.</param>
public sealed class CasoUsoContaReativar(OperacaoContas operacao)
{
    /// <summary>
    /// Reativa a conta.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="idUsuario">Conta-alvo.</param>
    /// <param name="requisicao">Senha provisória, já na política.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A conta, ou o erro esperado.</returns>
    public Task<Resultado<ContaApresentada>> ExecutarAsync(
        SessaoCorrente atual,
        Guid idUsuario,
        RequisicaoSenhaProvisoria requisicao,
        CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(requisicao);
        return operacao.ComandoAsync(
            atual,
            autor => new ComandoConta(
                idUsuario,
                autor.IdUsuario,
                AcaoConta.Reativar,
                Senha: requisicao.Senha,
                SenhaProvisoriaAte: operacao.Agora.Add(RegrasSenhaProvisoria.Validade)),
            tokenCancelamento);
    }
}

/// <summary>
/// <c>POST /api/v1/accounts/{id}/reset-password</c>: senha provisória nova; encerra as sessões; não
/// reabre a correção de dados.
/// </summary>
/// <param name="operacao">Passos comuns.</param>
public sealed class CasoUsoContaRedefinirSenha(OperacaoContas operacao)
{
    /// <summary>
    /// Redefine a senha.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="idUsuario">Conta-alvo.</param>
    /// <param name="requisicao">Senha provisória, já na política.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A conta, ou o erro esperado.</returns>
    public Task<Resultado<ContaApresentada>> ExecutarAsync(
        SessaoCorrente atual,
        Guid idUsuario,
        RequisicaoSenhaProvisoria requisicao,
        CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(requisicao);
        return operacao.ComandoAsync(
            atual,
            autor => new ComandoConta(
                idUsuario,
                autor.IdUsuario,
                AcaoConta.RedefinirSenha,
                Senha: requisicao.Senha,
                SenhaProvisoriaAte: operacao.Agora.Add(RegrasSenhaProvisoria.Validade)),
            tokenCancelamento);
    }
}

/// <summary>
/// <c>POST /api/v1/accounts/{id}/end-sessions</c>: encerra todas as sessões vigentes da conta.
/// </summary>
/// <param name="operacao">Passos comuns.</param>
public sealed class CasoUsoContaEncerrarSessoes(OperacaoContas operacao)
{
    /// <summary>
    /// Encerra as sessões.
    /// </summary>
    /// <param name="atual">Sessão corrente.</param>
    /// <param name="idUsuario">Conta-alvo.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>A conta, ou o erro esperado.</returns>
    public Task<Resultado<ContaApresentada>> ExecutarAsync(SessaoCorrente atual, Guid idUsuario, CancellationToken tokenCancelamento) =>
        operacao.ComandoAsync(atual, autor => new ComandoConta(idUsuario, autor.IdUsuario, AcaoConta.EncerrarSessoes), tokenCancelamento);
}

/// <summary>
/// Leitura do motivo já validado.
/// </summary>
internal static class Motivo
{
    /// <summary>
    /// Lê o motivo do contrato.
    /// </summary>
    /// <param name="requisicao">Requisição validada.</param>
    /// <returns>Motivo.</returns>
    /// <exception cref="ArgumentException">Motivo fora do contrato que chegou sem validação.</exception>
    public static MotivoSituacaoConta Ler(RequisicaoMotivoSituacaoConta requisicao)
    {
        ArgumentNullException.ThrowIfNull(requisicao);
        return ValoresContratoConta.TentarLerMotivo(requisicao.Motivo, out MotivoSituacaoConta motivo)
            ? motivo
            : throw new ArgumentException("Motivo fora do contrato chegou ao caso de uso sem validação.", nameof(requisicao));
    }
}

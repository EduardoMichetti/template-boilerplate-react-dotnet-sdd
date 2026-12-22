namespace App.Api.Accounts;

using System.Diagnostics;
using App.Api.Access;
using App.Api.Diagnostics;
using App.Api.Modules;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Platform.Application.Access;
using Platform.Application.Access.Accounts;
using Platform.Application.Auditing;
using Platform.Domain.Access;
using Platform.Domain.Results;
using Platform.Modules;

/// <summary>
/// Rotas <c>/api/v1/accounts</c>: lista, detalhe, criação, correção e um comando por ação.
/// Ordem: tenant → sessão → corpo e parâmetros → CSRF → instalação ativa → senha definitiva → permissão →
/// limite por conta (só mutações) → registro de uso → handler. Nada da conta-alvo é lido antes da permissão.
/// Cada resposta registra rota, código, <c>IdOperacao</c> e <c>traceId</c>, sem dado pessoal.
/// </summary>
public static partial class EndpointsContas
{
    private const string RotaContas = "/accounts";
    private const string RotaConta = "/accounts/{id}";
    private const string Sucesso = "SUCESSO";

    /// <summary>
    /// Registra as regras, a apresentação e os casos de uso.
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    /// <returns>A mesma coleção.</returns>
    public static IServiceCollection AdicionarCasosUsoContas(this IServiceCollection servicos)
    {
        servicos.AddScoped<RegrasAcoesConta>();
        servicos.AddScoped<ApresentacaoConta>();
        servicos.AddScoped<OperacaoContas>();
        servicos.AddScoped<CasoUsoContasListar>();
        servicos.AddScoped<CasoUsoContaConsultar>();
        servicos.AddScoped<CasoUsoContaCriar>();
        servicos.AddScoped<CasoUsoContaCorrigir>();
        servicos.AddScoped<CasoUsoContaTrocarPerfil>();
        servicos.AddScoped<CasoUsoContaBloquear>();
        servicos.AddScoped<CasoUsoContaDesbloquear>();
        servicos.AddScoped<CasoUsoContaDesativar>();
        servicos.AddScoped<CasoUsoContaReativar>();
        servicos.AddScoped<CasoUsoContaRedefinirSenha>();
        servicos.AddScoped<CasoUsoContaEncerrarSessoes>();
        return servicos;
    }

    /// <summary>
    /// Mapeia as rotas no grupo <c>/api/v1</c>.
    /// </summary>
    /// <param name="grupo">Grupo <c>/api/v1</c>.</param>
    /// <returns>O mesmo grupo.</returns>
    public static RouteGroupBuilder MapearEndpointsContas(this RouteGroupBuilder grupo)
    {
        ArgumentNullException.ThrowIfNull(grupo);
        Leitura(grupo.MapGet(RotaContas, ListarAsync).AddEndpointFilter<RouteHandlerBuilder, FiltroValidacaoListaContas>())
            .WithName("listAccounts")
            .WithSummary("Listar as contas da empresa com busca, filtros, ordem e página")
            .Produces<RespostaPaginaContas>(StatusCodes.Status200OK, "application/json");

        Leitura(grupo.MapGet(RotaConta, ConsultarAsync))
            .WithName("getAccount")
            .WithSummary("Consultar uma conta com as ações que a conta autenticada pode fazer")
            .Produces<RespostaDetalheConta>(StatusCodes.Status200OK, "application/json")
            .ProducesProblem(StatusCodes.Status404NotFound);

        Mutacao(grupo.MapPost(RotaContas, CriarAsync))
            .WithName("createAccount")
            .WithSummary("Criar uma conta com senha provisória")
            .Accepts<RequisicaoCriarConta>("application/json")
            .Produces<RespostaDetalheConta>(StatusCodes.Status201Created, "application/json");

        Comando(grupo.MapPatch(RotaConta, CorrigirAsync), "correctAccount", "Corrigir nome e e-mail antes do primeiro acesso")
            .Accepts<RequisicaoCorrigirConta>("application/json");
        Comando(grupo.MapPost($"{RotaConta}/change-profile", TrocarPerfilAsync), "changeAccountProfile", "Trocar o perfil e encerrar as sessões")
            .Accepts<RequisicaoTrocarPerfilConta>("application/json");
        Comando(grupo.MapPost($"{RotaConta}/block", BloquearAsync), "blockAccount", "Bloquear a conta com motivo e encerrar as sessões")
            .Accepts<RequisicaoMotivoSituacaoConta>("application/json");
        Comando(grupo.MapPost($"{RotaConta}/unblock", DesbloquearAsync), "unblockAccount", "Retirar o bloqueio administrativo e o temporário");
        Comando(grupo.MapPost($"{RotaConta}/deactivate", DesativarAsync), "deactivateAccount", "Desativar a conta com motivo e encerrar as sessões")
            .Accepts<RequisicaoMotivoSituacaoConta>("application/json");
        Comando(grupo.MapPost($"{RotaConta}/reactivate", ReativarAsync), "reactivateAccount", "Reativar a conta com senha provisória nova")
            .Accepts<RequisicaoSenhaProvisoria>("application/json");
        Comando(grupo.MapPost($"{RotaConta}/reset-password", RedefinirSenhaAsync), "resetAccountPassword", "Definir senha provisória nova e encerrar as sessões")
            .Accepts<RequisicaoSenhaProvisoria>("application/json");
        Comando(grupo.MapPost($"{RotaConta}/end-sessions", EncerrarSessoesAsync), "endAccountSessions", "Encerrar todas as sessões da conta");
        return grupo;
    }

    private static RouteHandlerBuilder Leitura(RouteHandlerBuilder rota) =>
        rota
            .WithMetadata(new RotaAcessoL2())
            .RequireAuthorization(ConfiguracaoAutenticacaoSessao.PoliticaRecursoProprio)
            .ExigirInstalacaoAtiva()
            .ExigirSenhaDefinitiva()
            .ExigirPermissao(CodigosPermissao.FundacaoContasLer)
            .RegistrarUsoSessao()
            .WithTags("Accounts")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static RouteHandlerBuilder Mutacao(RouteHandlerBuilder rota) =>
        rota
            .WithMetadata(new RotaAcessoL2())
            .RequireAuthorization(ConfiguracaoAutenticacaoSessao.PoliticaRecursoProprio)
            .AddEndpointFilter<RouteHandlerBuilder, FiltroCsrfMetodosNaoSeguros>()
            .ExigirInstalacaoAtiva()
            .ExigirSenhaDefinitiva()
            .ExigirPermissao(CodigosPermissao.FundacaoContasGerenciar)
            .LimitarPorConta(OpcoesLimiteContas.PoliticaMutacoesContas)
            .RegistrarUsoSessao()
            .WithTags("Accounts")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static RouteHandlerBuilder Comando(RouteHandlerBuilder rota, string nome, string resumo) =>
        Mutacao(rota)
            .WithName(nome)
            .WithSummary(resumo)
            .Produces<RespostaDetalheConta>(StatusCodes.Status200OK, "application/json")
            .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> ListarAsync(
        [AsParameters] ParametrosConsultaContas parametros,
        HttpContext contexto,
        CasoUsoContasListar casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento)
    {
        if (estado.Sessao is not { } sessao)
        {
            return RegistroNegacaoSessao.Resultado(contexto);
        }

        Resultado<PaginaContas> resultado = await casoUso.ExecutarAsync(sessao, parametros.ParaRequisicao(), tokenCancelamento);
        if (!resultado.EhSucesso)
        {
            return Recusa(contexto, resultado.Erro!);
        }

        PaginaContas pagina = resultado.Valor;
        return Ok(contexto, new RespostaPaginaContas(
            [.. pagina.Itens.Select(RespostaResumoConta.De)],
            pagina.Pagina,
            pagina.TamanhoPagina,
            pagina.TotalItens,
            pagina.TotalPaginas));
    }

    private static async Task<IResult> ConsultarAsync(
        Guid id,
        HttpContext contexto,
        CasoUsoContaConsultar casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento)
    {
        if (estado.Sessao is not { } sessao)
        {
            return RegistroNegacaoSessao.Resultado(contexto);
        }

        return Detalhe(contexto, await casoUso.ExecutarAsync(sessao, id, tokenCancelamento));
    }

    private static async Task<IResult> CriarAsync(
        RequisicaoCriarConta corpo,
        HttpContext contexto,
        CasoUsoContaCriar casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento)
    {
        if (estado.Sessao is not { } sessao)
        {
            return RegistroNegacaoSessao.Resultado(contexto);
        }

        Resultado<ContaApresentada> resultado = await casoUso.ExecutarAsync(sessao, corpo, tokenCancelamento);
        if (!resultado.EhSucesso)
        {
            return Recusa(contexto, resultado.Erro!);
        }

        RespostaDetalheConta detalhe = RespostaDetalheConta.De(resultado.Valor);
        RegistrarSucesso(contexto);
        contexto.Response.Headers.CacheControl = "no-store";
        return Results.Created($"/api/v1/accounts/{detalhe.Id}", detalhe);
    }

    private static async Task<IResult> CorrigirAsync(
        Guid id,
        RequisicaoCorrigirConta corpo,
        HttpContext contexto,
        CasoUsoContaCorrigir casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento) =>
        estado.Sessao is { } sessao
            ? Detalhe(contexto, await casoUso.ExecutarAsync(sessao, id, corpo, tokenCancelamento))
            : RegistroNegacaoSessao.Resultado(contexto);

    private static async Task<IResult> TrocarPerfilAsync(
        Guid id,
        RequisicaoTrocarPerfilConta corpo,
        HttpContext contexto,
        CasoUsoContaTrocarPerfil casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento) =>
        estado.Sessao is { } sessao
            ? Detalhe(contexto, await casoUso.ExecutarAsync(sessao, id, corpo, tokenCancelamento))
            : RegistroNegacaoSessao.Resultado(contexto);

    private static async Task<IResult> BloquearAsync(
        Guid id,
        RequisicaoMotivoSituacaoConta corpo,
        HttpContext contexto,
        CasoUsoContaBloquear casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento) =>
        estado.Sessao is { } sessao
            ? Detalhe(contexto, await casoUso.ExecutarAsync(sessao, id, corpo, tokenCancelamento))
            : RegistroNegacaoSessao.Resultado(contexto);

    private static async Task<IResult> DesbloquearAsync(
        Guid id,
        HttpContext contexto,
        CasoUsoContaDesbloquear casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento) =>
        estado.Sessao is { } sessao
            ? Detalhe(contexto, await casoUso.ExecutarAsync(sessao, id, tokenCancelamento))
            : RegistroNegacaoSessao.Resultado(contexto);

    private static async Task<IResult> DesativarAsync(
        Guid id,
        RequisicaoMotivoSituacaoConta corpo,
        HttpContext contexto,
        CasoUsoContaDesativar casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento) =>
        estado.Sessao is { } sessao
            ? Detalhe(contexto, await casoUso.ExecutarAsync(sessao, id, corpo, tokenCancelamento))
            : RegistroNegacaoSessao.Resultado(contexto);

    private static async Task<IResult> ReativarAsync(
        Guid id,
        RequisicaoSenhaProvisoria corpo,
        HttpContext contexto,
        CasoUsoContaReativar casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento) =>
        estado.Sessao is { } sessao
            ? Detalhe(contexto, await casoUso.ExecutarAsync(sessao, id, corpo, tokenCancelamento))
            : RegistroNegacaoSessao.Resultado(contexto);

    private static async Task<IResult> RedefinirSenhaAsync(
        Guid id,
        RequisicaoSenhaProvisoria corpo,
        HttpContext contexto,
        CasoUsoContaRedefinirSenha casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento) =>
        estado.Sessao is { } sessao
            ? Detalhe(contexto, await casoUso.ExecutarAsync(sessao, id, corpo, tokenCancelamento))
            : RegistroNegacaoSessao.Resultado(contexto);

    private static async Task<IResult> EncerrarSessoesAsync(
        Guid id,
        HttpContext contexto,
        CasoUsoContaEncerrarSessoes casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento) =>
        estado.Sessao is { } sessao
            ? Detalhe(contexto, await casoUso.ExecutarAsync(sessao, id, tokenCancelamento))
            : RegistroNegacaoSessao.Resultado(contexto);

    private static IResult Detalhe(HttpContext contexto, Resultado<ContaApresentada> resultado) =>
        resultado.EhSucesso
            ? Ok(contexto, RespostaDetalheConta.De(resultado.Valor))
            : Recusa(contexto, resultado.Erro!);

    private static IResult Ok<T>(HttpContext contexto, T corpo)
    {
        RegistrarSucesso(contexto);
        contexto.Response.Headers.CacheControl = "no-store";
        return Results.Ok(corpo);
    }

    /// <summary>
    /// Recusa da regra (404, 409, 422) com o registro da rota e do código; conta autora ausente responde como
    /// sessão inválida.
    /// </summary>
    private static IResult Recusa(HttpContext contexto, Erro erro)
    {
        if (string.Equals(erro.Codigo, ErrosAcesso.AutenticacaoNecessaria.Codigo, StringComparison.Ordinal))
        {
            return RegistroNegacaoSessao.Resultado(contexto);
        }

        ProblemDetails problema = ConfiguracaoProblemDetails.DeErro(erro);
        Registrar(contexto, erro.Codigo, (string)problema.Extensions["traceId"]!);
        return ConfiguracaoProblemDetails.Resultado(problema);
    }

    private static void RegistrarSucesso(HttpContext contexto)
    {
        ActivityTraceId idRastreio = Activity.Current?.TraceId ?? default;
        Registrar(contexto, Sucesso, (idRastreio == default ? ActivityTraceId.CreateRandom() : idRastreio).ToHexString());
    }

    private static void Registrar(HttpContext contexto, string codigo, string traceId)
    {
        IServiceProvider servicos = contexto.RequestServices;
        ILogger registrador = servicos.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(EndpointsContas).FullName!);
        string rota = (contexto.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "/api/v1/accounts";
        RegistrarOperacao(registrador, contexto.Request.Method, rota, codigo, traceId, servicos.GetRequiredService<IContextoOperacao>().IdOperacao);
    }

    [LoggerMessage(EventId = 1004, EventName = "OperacaoContas", Level = LogLevel.Information,
        Message = "Operação de contas. Metodo: {Metodo}; Rota: {Rota}; Codigo: {Codigo}; TraceId: {TraceId}; IdOperacao: {IdOperacao}")]
    private static partial void RegistrarOperacao(ILogger registrador, string metodo, string rota, string codigo, string traceId, Guid idOperacao);
}

/// <summary>
/// Na lista: valida os parâmetros da query antes da instalação, da senha e da permissão, com o
/// mesmo 400 <c>INPUT_INVALID</c> do <see cref="FiltroValidacaoRequisicao"/> (chaves pelos nomes do contrato).
/// </summary>
public sealed class FiltroValidacaoListaContas : IEndpointFilter
{
    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        ParametrosConsultaContas parametros = context.Arguments.OfType<ParametrosConsultaContas>().Single();
        IValidator<RequisicaoListarContas> validador = context.HttpContext.RequestServices.GetRequiredService<IValidator<RequisicaoListarContas>>();
        ValidationResult resultado = await validador.ValidateAsync(parametros.ParaRequisicao(), context.HttpContext.RequestAborted);
        if (resultado.IsValid)
        {
            return await next(context);
        }

        Dictionary<string, string[]> erros = resultado.Errors
            .GroupBy(e => e.PropertyName, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        return ConfiguracaoProblemDetails.Resultado(ConfiguracaoProblemDetails.EntradaInvalida(erros));
    }
}

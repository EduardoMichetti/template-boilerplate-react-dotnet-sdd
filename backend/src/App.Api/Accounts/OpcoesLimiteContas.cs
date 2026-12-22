namespace App.Api.Accounts;

using System.Threading.RateLimiting;
using App.Api.Access;
using App.Api.Diagnostics;

/// <summary>
/// Limites por conta das rotas de contas e da própria conta, no padrão de
/// <see cref="OpcoesLimiteLogin"/>: fixos em produção, sem configuração; só a fábrica de testes troca a instância.
/// </summary>
public sealed class OpcoesLimiteContas
{
    /// <summary>Nome da política das mutações de contas (soma das rotas <c>/accounts</c>).</summary>
    public const string PoliticaMutacoesContas = "LimiteMutacoesContas";

    /// <summary>Nome da política da troca da própria senha.</summary>
    public const string PoliticaTrocaSenha = "LimiteTrocaSenha";

    /// <summary>Mutações de contas aceitas por conta autenticada em cada janela.</summary>
    public int MutacoesContasPorJanela { get; init; } = 10;

    /// <summary>Trocas da própria senha aceitas por conta autenticada em cada janela.</summary>
    public int TrocasSenhaPorJanela { get; init; } = 3;

    /// <summary>Janela fixa das duas políticas.</summary>
    public TimeSpan Janela { get; init; } = TimeSpan.FromMinutes(1);
}

/// <summary>
/// Limitadores particionados pelo <c>IdUsuario</c> autenticado (janela fixa, fila zero), um por política.
/// Singleton: o estado das janelas vale para toda a instalação.
/// </summary>
public sealed class LimitadoresContas : IDisposable
{
    private readonly Dictionary<string, PartitionedRateLimiter<Guid>> _limitadores;

    /// <summary>
    /// Cria os limitadores a partir das opções vigentes.
    /// </summary>
    /// <param name="opcoes">Limites.</param>
    public LimitadoresContas(OpcoesLimiteContas opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        Janela = opcoes.Janela;
        _limitadores = new Dictionary<string, PartitionedRateLimiter<Guid>>(StringComparer.Ordinal)
        {
            [OpcoesLimiteContas.PoliticaMutacoesContas] = Criar(opcoes.MutacoesContasPorJanela, opcoes.Janela),
            [OpcoesLimiteContas.PoliticaTrocaSenha] = Criar(opcoes.TrocasSenhaPorJanela, opcoes.Janela),
        };
    }

    /// <summary>Janela usada no <c>Retry-After</c> quando o lease não informa a espera.</summary>
    public TimeSpan Janela { get; }

    /// <summary>
    /// Limitador da política.
    /// </summary>
    /// <param name="politica">Nome da política.</param>
    /// <returns>Limitador.</returns>
    public PartitionedRateLimiter<Guid> Da(string politica) =>
        _limitadores.TryGetValue(politica, out PartitionedRateLimiter<Guid>? limitador)
            ? limitador
            : throw new ArgumentException($"Política de limite desconhecida: {politica}.", nameof(politica));

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (PartitionedRateLimiter<Guid> limitador in _limitadores.Values)
        {
            limitador.Dispose();
        }
    }

    private static PartitionedRateLimiter<Guid> Criar(int limite, TimeSpan janela) =>
        PartitionedRateLimiter.Create<Guid, Guid>(id => RateLimitPartition.GetFixedWindowLimiter(id, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limite,
            Window = janela,
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true,
        }));
}

/// <summary>
/// Limite de taxa por conta: depois da autenticação, da instalação ativa, da senha definitiva e
/// da permissão; antes do registro de uso, então a recusa 429 <c>RATE_LIMITED</c> (com <c>Retry-After</c>) não
/// renova a sessão.
/// </summary>
/// <param name="politica">Nome da política em <see cref="OpcoesLimiteContas"/>.</param>
public sealed class FiltroLimiteTaxaConta(string politica) : IEndpointFilter
{
    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        IServiceProvider servicos = context.HttpContext.RequestServices;
        if (servicos.GetRequiredService<EstadoRequisicaoAcesso>().Sessao is not { } sessao)
        {
            return RegistroNegacaoSessao.Resultado(context.HttpContext);
        }

        LimitadoresContas limitadores = servicos.GetRequiredService<LimitadoresContas>();
        using RateLimitLease lease = limitadores.Da(politica).AttemptAcquire(sessao.IdUsuario);
        if (!lease.IsAcquired)
        {
            int segundos = lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan espera)
                ? Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds))
                : Math.Max(1, (int)Math.Ceiling(limitadores.Janela.TotalSeconds));
            return ConfiguracaoProblemDetails.Resultado(ConfiguracaoProblemDetails.LimiteExcedido(), segundos);
        }

        return await next(context);
    }
}

/// <summary>
/// Registro e aplicação dos limites por conta.
/// </summary>
public static class ConfiguracaoLimiteContas
{
    /// <summary>
    /// Registra as opções e os limitadores (singletons).
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    /// <returns>A mesma coleção.</returns>
    public static IServiceCollection AdicionarLimiteContas(this IServiceCollection servicos)
    {
        servicos.AddSingleton<OpcoesLimiteContas>();
        servicos.AddSingleton<LimitadoresContas>();
        return servicos;
    }

    /// <summary>
    /// Aplica a política na rota (depois da permissão, antes do registro de uso).
    /// </summary>
    /// <typeparam name="TConstrutor">Construtor do endpoint.</typeparam>
    /// <param name="construtor">Construtor.</param>
    /// <param name="politica">Nome da política.</param>
    /// <returns>O mesmo construtor.</returns>
    public static TConstrutor LimitarPorConta<TConstrutor>(this TConstrutor construtor, string politica)
        where TConstrutor : IEndpointConventionBuilder =>
        construtor.AddEndpointFilter(new FiltroLimiteTaxaConta(politica));
}

namespace App.Api.Access;

using App.Api.Diagnostics;
using Microsoft.Extensions.Options;
using Platform.Application.Access;
using Platform.Application.Configuration;
using Platform.Domain.Tenancy;

/// <summary>
/// Instalação ativa verificada como filtro de endpoint, depois da autenticação e da autorização
/// de recurso próprio e antes da permissão e do registro de uso. Instalação inativa → 409
/// <c>TENANT_UNAVAILABLE</c> sem chegar ao handler (e sem renovar a sessão). Os casos de uso mantêm a
/// mesma verificação (defesa em profundidade, mesma resposta).
/// </summary>
/// <param name="instalacao">Configuração da instalação.</param>
public sealed class FiltroInstalacaoAtiva(IOptions<OpcoesInstalacaoTenant> instalacao) : IEndpointFilter
{
    /// <inheritdoc />
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        return instalacao.Value.EstadoTenant == EstadoTenant.Ativo
            ? next(context)
            : ValueTask.FromResult<object?>(ConfiguracaoProblemDetails.Resultado(ErrosAcesso.TenantIndisponivel));
    }
}

/// <summary>
/// Extensões que aplicam a ordem de filtros a endpoints ou grupos de rotas (reutilizáveis pelas rotas de
/// módulos): instalação ativa → permissão → registro de uso → handler.
/// </summary>
public static class ExtensoesFiltrosSessao
{
    /// <summary>
    /// Exige instalação ativa (409 <c>TENANT_UNAVAILABLE</c>).
    /// </summary>
    /// <typeparam name="TConstrutor">Endpoint ou grupo.</typeparam>
    /// <param name="construtor">Construtor.</param>
    /// <returns>O mesmo construtor.</returns>
    public static TConstrutor ExigirInstalacaoAtiva<TConstrutor>(this TConstrutor construtor)
        where TConstrutor : IEndpointConventionBuilder =>
        construtor.AddEndpointFilter<TConstrutor, FiltroInstalacaoAtiva>();

    /// <summary>
    /// Registra o uso da sessão imediatamente antes do handler (requisição autenticada aceita).
    /// </summary>
    /// <typeparam name="TConstrutor">Endpoint ou grupo.</typeparam>
    /// <param name="construtor">Construtor.</param>
    /// <returns>O mesmo construtor.</returns>
    /// <summary>
    /// Registra <see cref="FiltroTrocaSenhaPendente"/> e o marcador <see cref="ExigeSenhaDefinitiva"/>,
    /// que o teste de arquitetura confere: toda rota protegida o recebe.
    /// </summary>
    /// <typeparam name="TConstrutor">Construtor do endpoint ou grupo.</typeparam>
    /// <param name="construtor">Construtor.</param>
    /// <returns>O mesmo construtor.</returns>
    public static TConstrutor ExigirSenhaDefinitiva<TConstrutor>(this TConstrutor construtor)
        where TConstrutor : IEndpointConventionBuilder =>
        construtor
            .WithMetadata(ExigeSenhaDefinitiva.Instancia)
            .AddEndpointFilter<TConstrutor, FiltroTrocaSenhaPendente>();

    /// <summary>
    /// Marca a rota como parte da lista permitida com senha provisória. Só as cinco rotas da lista permitida.
    /// </summary>
    /// <typeparam name="TConstrutor">Construtor do endpoint.</typeparam>
    /// <param name="construtor">Construtor.</param>
    /// <returns>O mesmo construtor.</returns>
    public static TConstrutor LiberarComSenhaProvisoria<TConstrutor>(this TConstrutor construtor)
        where TConstrutor : IEndpointConventionBuilder =>
        construtor.WithMetadata(LiberadaComSenhaProvisoria.Instancia);

    public static TConstrutor RegistrarUsoSessao<TConstrutor>(this TConstrutor construtor)
        where TConstrutor : IEndpointConventionBuilder =>
        construtor.AddEndpointFilter<TConstrutor, FiltroRegistroUsoSessao>();
}

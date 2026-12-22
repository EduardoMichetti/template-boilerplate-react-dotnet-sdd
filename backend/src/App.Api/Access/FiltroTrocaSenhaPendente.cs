namespace App.Api.Access;

using App.Api.Diagnostics;
using Platform.Application.Access;

/// <summary>
/// Padrão negar da senha provisória: enquanto a conta autenticada tiver
/// <c>SenhaProvisoriaAte</c> preenchido, toda rota protegida responde 403 <c>PASSWORD_CHANGE_REQUIRED</c>,
/// sem renovar a sessão. Só as rotas marcadas com <see cref="LiberadaComSenhaProvisoria"/> passam. O estado vem
/// da mesma leitura da autenticação (<see cref="EstadoRequisicaoAcesso.Sessao"/>), sem consulta extra. Fica em
/// <c>App.Api</c>, junto dos demais filtros da fundação, porque as rotas de módulo o recebem pelo grupo em
/// <c>EndpointsModulos</c>.
/// </summary>
/// <param name="estado">Estado da requisição preenchido pela autenticação.</param>
public sealed class FiltroTrocaSenhaPendente(EstadoRequisicaoAcesso estado) : IEndpointFilter
{
    /// <inheritdoc />
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        bool liberada = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<LiberadaComSenhaProvisoria>() is not null;
        return liberada || estado.Sessao?.SenhaProvisoriaAte is null
            ? next(context)
            : ValueTask.FromResult<object?>(ConfiguracaoProblemDetails.Resultado(ErrosAcesso.TrocaSenhaExigida));
    }
}

/// <summary>
/// Metadado da lista permitida com senha provisória: <c>GET /api/v1/me</c>, <c>GET /api/v1/tenant</c>,
/// <c>GET /api/v1/antiforgery-token</c>, <c>DELETE /api/v1/sessions/current</c> e <c>PUT /api/v1/me/password</c>.
/// </summary>
public sealed class LiberadaComSenhaProvisoria
{
    private LiberadaComSenhaProvisoria()
    {
    }

    /// <summary>Instância única.</summary>
    public static LiberadaComSenhaProvisoria Instancia { get; } = new();
}

/// <summary>
/// Marcador de endpoint de que <see cref="FiltroTrocaSenhaPendente"/> foi registrado (filtros não aparecem nos
/// metadados); o teste de arquitetura da lista permitida exige-o em toda rota protegida.
/// </summary>
public sealed class ExigeSenhaDefinitiva
{
    private ExigeSenhaDefinitiva()
    {
    }

    /// <summary>Instância única.</summary>
    public static ExigeSenhaDefinitiva Instancia { get; } = new();
}

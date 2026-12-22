namespace App.Api.Accounts;

using System.Text.Json.Serialization;
using App.Api.Access;
using App.Api.Diagnostics;
using Platform.Application.Access;
using Platform.Application.Access.Accounts;
using Platform.Domain.Access;
using Platform.Domain.Results;
using Platform.Modules;

/// <summary>
/// <c>GET /api/v1/profiles</c>: perfis do catálogo efetivo para a conta autenticada.
/// </summary>
public static class EndpointsPerfis
{
    /// <summary>
    /// Registra o caso de uso.
    /// </summary>
    /// <param name="servicos">Coleção de serviços.</param>
    /// <returns>A mesma coleção.</returns>
    public static IServiceCollection AdicionarCasosUsoPerfis(this IServiceCollection servicos)
    {
        servicos.AddScoped<CasoUsoListarPerfis>();
        return servicos;
    }

    /// <summary>
    /// Mapeia a rota no grupo <c>/api/v1</c>.
    /// </summary>
    /// <param name="grupo">Grupo <c>/api/v1</c>.</param>
    /// <returns>O mesmo grupo.</returns>
    public static RouteGroupBuilder MapearEndpointsPerfis(this RouteGroupBuilder grupo)
    {
        // Autorização → instalação ativa → senha definitiva → foundation.accounts.read → registro de uso → handler.
        grupo.MapGet("/profiles", ListarPerfisAsync)
            .WithMetadata(new RotaAcessoL2())
            .RequireAuthorization(ConfiguracaoAutenticacaoSessao.PoliticaRecursoProprio)
            .ExigirInstalacaoAtiva()
            .ExigirSenhaDefinitiva()
            .ExigirPermissao(CodigosPermissao.FundacaoContasLer)
            .RegistrarUsoSessao()
            .WithName("listProfiles")
            .WithTags("Accounts")
            .WithSummary("Listar os perfis com as permissões efetivas e se a conta autenticada pode atribuí-los")
            .Produces<RespostaListaPerfis>(StatusCodes.Status200OK, "application/json")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return grupo;
    }

    private static async Task<IResult> ListarPerfisAsync(
        HttpContext contexto,
        CasoUsoListarPerfis casoUso,
        EstadoRequisicaoAcesso estado,
        CancellationToken tokenCancelamento)
    {
        if (estado.Sessao is not { } sessao)
        {
            return RegistroNegacaoSessao.Resultado(contexto);
        }

        Resultado<IReadOnlyList<PerfilListado>> resultado = await casoUso.ExecutarAsync(sessao, tokenCancelamento);
        if (!resultado.EhSucesso)
        {
            return string.Equals(resultado.Erro!.Codigo, ErrosAcesso.AutenticacaoNecessaria.Codigo, StringComparison.Ordinal)
                ? RegistroNegacaoSessao.Resultado(contexto)
                : ConfiguracaoProblemDetails.Resultado(resultado.Erro!);
        }

        contexto.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new RespostaListaPerfis(resultado.Valor
            .Select(p => new RespostaPerfil(
                p.Codigo,
                p.Nome,
                p.Permissoes.Select(d => new RespostaDetalhePermissao(d.Codigo, d.Descricao)).ToArray(),
                p.Atribuivel))
            .ToArray()));
    }
}

/// <summary>
/// <c>ProfileList</c> do contrato.
/// </summary>
/// <param name="Itens">Perfis na ordem de declaração.</param>
public sealed record RespostaListaPerfis([property: JsonPropertyName("items")] IReadOnlyList<RespostaPerfil> Itens);

/// <summary>
/// <c>Profile</c> do contrato.
/// </summary>
/// <param name="Codigo">Código estável.</param>
/// <param name="Nome">Nome pt-BR.</param>
/// <param name="Permissoes">Permissões efetivas ordenadas por código.</param>
/// <param name="Atribuivel">Falso quando contém permissão que a conta autenticada não tem.</param>
public sealed record RespostaPerfil(
    [property: JsonPropertyName("code")] string Codigo,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("permissions")] IReadOnlyList<RespostaDetalhePermissao> Permissoes,
    [property: JsonPropertyName("assignable")] bool Atribuivel);

namespace Platform.Application.Access.Accounts;

using System.Text.Json.Serialization;

/// <summary>
/// Corpo de <c>POST /api/v1/accounts</c>: a conta nasce com senha provisória.
/// </summary>
public sealed class RequisicaoCriarConta
{
    /// <summary>Nome de exibição (1 a 120 depois de aparar).</summary>
    [JsonPropertyName("displayName")]
    public string NomeExibicao { get; init; } = string.Empty;

    /// <summary>E-mail de acesso (1 a 254 depois de aparar), único sem diferenciar maiúsculas.</summary>
    [JsonPropertyName("email")]
    public string Email { get; init; } = string.Empty;

    /// <summary>Código do perfil, no formato do catálogo.</summary>
    [JsonPropertyName("profile")]
    public string Perfil { get; init; } = string.Empty;

    /// <summary>Senha provisória, na política de senha.</summary>
    [JsonPropertyName("password")]
    public string Senha { get; init; } = string.Empty;
}

/// <summary>
/// Corpo de <c>PATCH /api/v1/accounts/{id}</c>: ao menos um dos campos.
/// </summary>
public sealed class RequisicaoCorrigirConta
{
    /// <summary>Nome novo, quando informado.</summary>
    [JsonPropertyName("displayName")]
    public string? NomeExibicao { get; init; }

    /// <summary>E-mail novo, quando informado.</summary>
    [JsonPropertyName("email")]
    public string? Email { get; init; }
}

/// <summary>
/// Corpo de <c>POST /api/v1/accounts/{id}/change-profile</c>.
/// </summary>
public sealed class RequisicaoTrocarPerfilConta
{
    /// <summary>Código do perfil novo.</summary>
    [JsonPropertyName("profile")]
    public string Perfil { get; init; } = string.Empty;
}

/// <summary>
/// Corpo de <c>block</c> e <c>deactivate</c>: o motivo é obrigatório pela interface.
/// </summary>
public sealed class RequisicaoMotivoSituacaoConta
{
    /// <summary><c>dismissal</c>, <c>leave</c>, <c>suspectedMisuse</c> ou <c>other</c>.</summary>
    [JsonPropertyName("reason")]
    public string Motivo { get; init; } = string.Empty;
}

/// <summary>
/// Corpo de <c>reactivate</c> e <c>reset-password</c>: senha provisória nova.
/// </summary>
public sealed class RequisicaoSenhaProvisoria
{
    /// <summary>Senha provisória, na política de senha.</summary>
    [JsonPropertyName("password")]
    public string Senha { get; init; } = string.Empty;
}

/// <summary>
/// Parâmetros de <c>GET /api/v1/accounts</c>, crus como vieram na query, para o validador
/// responder 400 com o nome do parâmetro (inclusive número fora do formato).
/// </summary>
public sealed class RequisicaoListarContas
{
    /// <summary>Busca por nome ou e-mail (1 a 120).</summary>
    [JsonPropertyName("search")]
    public string? Busca { get; init; }

    /// <summary><c>active</c>, <c>blocked</c> ou <c>deactivated</c>.</summary>
    [JsonPropertyName("status")]
    public string? Situacao { get; init; }

    /// <summary>Código do perfil.</summary>
    [JsonPropertyName("profile")]
    public string? Perfil { get; init; }

    /// <summary><c>never</c>, <c>over30</c> ou <c>over90</c>.</summary>
    [JsonPropertyName("lastAccess")]
    public string? UltimoAcesso { get; init; }

    /// <summary><c>name</c> (padrão) ou <c>lastAccess</c>.</summary>
    [JsonPropertyName("sort")]
    public string? Ordem { get; init; }

    /// <summary>Página, de 1 a 100000 (padrão 1).</summary>
    [JsonPropertyName("page")]
    public string? Pagina { get; init; }

    /// <summary>Tamanho da página, de 1 a 100 (padrão 20).</summary>
    [JsonPropertyName("pageSize")]
    public string? TamanhoPagina { get; init; }
}

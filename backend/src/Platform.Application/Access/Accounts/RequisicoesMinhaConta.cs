namespace Platform.Application.Access.Accounts;

using System.Text.Json.Serialization;

/// <summary>
/// Corpo de <c>PUT /api/v1/me/password</c>. A confirmação da nova senha fica só na interface.
/// </summary>
public sealed class RequisicaoTrocarPropriaSenha
{
    /// <summary>Senha atual, conferida pelo Identity (1 a 128).</summary>
    [JsonPropertyName("currentPassword")]
    public string SenhaAtual { get; init; } = string.Empty;

    /// <summary>Nova senha, na política de senha e diferente da atual.</summary>
    [JsonPropertyName("newPassword")]
    public string NovaSenha { get; init; } = string.Empty;
}

/// <summary>
/// Corpo de <c>PATCH /api/v1/me</c>: só o nome de exibição; o e-mail não é alterável.
/// </summary>
public sealed class RequisicaoAtualizarMinhaConta
{
    /// <summary>Nome de exibição; gravado sem espaços nas pontas (1 a 120 depois de aparar).</summary>
    [JsonPropertyName("displayName")]
    public string NomeExibicao { get; init; } = string.Empty;
}

/// <summary>
/// Corpo de <c>PUT /api/v1/me/theme</c>.
/// </summary>
public sealed class RequisicaoPreferenciaTema
{
    /// <summary>Valor do contrato: <c>system</c>, <c>light</c> ou <c>dark</c>.</summary>
    [JsonPropertyName("theme")]
    public string Tema { get; init; } = string.Empty;
}

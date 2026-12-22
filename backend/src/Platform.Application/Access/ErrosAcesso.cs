namespace Platform.Application.Access;

using Platform.Domain.Results;

/// <summary>
/// Catálogo de plataforma dos erros de acesso (únicos a usar <see cref="TipoErro.NaoAutenticado"/>).
/// Códigos publicados nunca mudam de significado nem são reaproveitados.
/// </summary>
public static class ErrosAcesso
{
    /// <summary>
    /// Login recusado de forma genérica (tenant divergente/inativo, credencial inválida, conta bloqueada ou desativada).
    /// </summary>
    public static readonly Erro CredenciaisInvalidas = new("AUTH_INVALID", "Credenciais inválidas.", TipoErro.NaoAutenticado);

    /// <summary>
    /// Sessão ausente, inválida, expirada ou revogada.
    /// </summary>
    public static readonly Erro AutenticacaoNecessaria = new("AUTH_REQUIRED", "Autenticação necessária.", TipoErro.NaoAutenticado);

    /// <summary>
    /// Header de tenant divergente ou concessão local ausente.
    /// </summary>
    public static readonly Erro AcessoTenantNegado = new("TENANT_ACCESS_DENIED", "Acesso negado.", TipoErro.AcessoNegado);

    /// <summary>
    /// Instalação inativa: consultas suspensas para sessão válida.
    /// </summary>
    public static readonly Erro TenantIndisponivel = new("TENANT_UNAVAILABLE", "Instalação indisponível no momento.", TipoErro.Conflito);

    /// <summary>
    /// Login com a senha provisória correta e vencida: sem sessão e sem contar falha.
    /// </summary>
    public static readonly Erro SenhaProvisoriaVencida = new("AUTH_PASSWORD_EXPIRED", "A senha provisória venceu.", TipoErro.NaoAutenticado);

    /// <summary>
    /// Sessão com senha provisória fora da lista permitida.
    /// </summary>
    public static readonly Erro TrocaSenhaExigida = new("PASSWORD_CHANGE_REQUIRED", "Troque a senha provisória para continuar.", TipoErro.AcessoNegado);

    /// <summary>
    /// Login perdeu a disputa pela mesma sessão anterior.
    /// </summary>
    public static readonly Erro ConflitoSessao = new("SESSION_CONFLICT", "A sessão foi alterada por outra operação; obtenha um novo token e tente novamente.", TipoErro.Conflito);
}

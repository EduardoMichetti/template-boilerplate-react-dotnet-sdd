namespace Platform.Domain.Access;

/// <summary>
/// Estado do último acesso: distingue a conta que nunca entrou da conta antiga sem registro.
/// </summary>
public enum EstadoUltimoAcesso
{
    /// <summary>Há registro do último acesso.</summary>
    Registrado = 0,

    /// <summary>Sem registro e sem primeiro acesso: a conta nunca entrou.</summary>
    Nunca = 1,

    /// <summary>Sem registro, com primeiro acesso: conta anterior ao registro do último acesso.</summary>
    Desconhecido = 2
}

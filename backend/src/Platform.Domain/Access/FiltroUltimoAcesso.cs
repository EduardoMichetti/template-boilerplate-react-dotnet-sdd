namespace Platform.Domain.Access;

/// <summary>
/// Filtro de último acesso da lista de contas.
/// </summary>
public enum FiltroUltimoAcesso
{
    /// <summary>Só as contas que nunca entraram.</summary>
    Nunca = 0,

    /// <summary>Último acesso registrado há mais de 30 dias.</summary>
    Mais30Dias = 1,

    /// <summary>Último acesso registrado há mais de 90 dias.</summary>
    Mais90Dias = 2
}

namespace Platform.Domain.Access;

/// <summary>
/// Preferência de tema da conta, persistida como texto em <c>access.usuarios.PreferenciaTema</c>.
/// </summary>
public enum PreferenciaTema
{
    /// <summary>Segue o esquema de cores do sistema operacional.</summary>
    Sistema = 0,

    /// <summary>Tema claro.</summary>
    Claro = 1,

    /// <summary>Tema escuro.</summary>
    Escuro = 2
}

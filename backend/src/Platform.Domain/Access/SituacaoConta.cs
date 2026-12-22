namespace Platform.Domain.Access;

/// <summary>
/// Situação da conta derivada das marcas persistidas e do instante atual; não persistida.
/// </summary>
public enum SituacaoConta
{
    /// <summary>Sem desativação, sem bloqueio administrativo e sem bloqueio temporário vigente.</summary>
    Ativa = 0,

    /// <summary>Bloqueio administrativo ou bloqueio temporário por tentativas ainda vigente.</summary>
    Bloqueada = 1,

    /// <summary>Desativada; prevalece sobre os bloqueios.</summary>
    Desativada = 2
}

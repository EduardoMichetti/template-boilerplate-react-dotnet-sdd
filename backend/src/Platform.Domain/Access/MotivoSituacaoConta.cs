namespace Platform.Domain.Access;

/// <summary>
/// Motivo do bloqueio administrativo ou da desativação da conta, persistido como texto.
/// </summary>
public enum MotivoSituacaoConta
{
    /// <summary>A pessoa saiu da empresa.</summary>
    Desligamento = 0,

    /// <summary>Afastamento temporário.</summary>
    Afastamento = 1,

    /// <summary>Suspeita de uso indevido da conta.</summary>
    SuspeitaUsoIndevido = 2,

    /// <summary>Outro motivo.</summary>
    Outro = 3
}

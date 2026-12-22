namespace Platform.Domain.Access;

/// <summary>
/// Situação da senha derivada de <c>SenhaProvisoriaAte</c> e do instante atual; não persistida.
/// </summary>
public enum SituacaoSenha
{
    /// <summary>Senha escolhida pela própria pessoa.</summary>
    Definitiva = 0,

    /// <summary>Senha definida por outra pessoa, ainda dentro do prazo.</summary>
    Provisoria = 1,

    /// <summary>Senha provisória com o prazo vencido: o login é recusado.</summary>
    ProvisoriaVencida = 2
}

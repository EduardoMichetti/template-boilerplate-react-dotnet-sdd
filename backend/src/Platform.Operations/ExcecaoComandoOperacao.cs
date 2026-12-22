namespace Platform.Operations;

/// <summary>
/// Recusa do interpretador com código próprio do contrato, em vez do genérico
/// <c>ARGUMENTO_INVALIDO</c>. Acontece antes de qualquer conexão: nada é gravado.
/// </summary>
public sealed class ExcecaoComandoOperacao : ArgumentException
{
    /// <summary>Comando antigo reconhecido só para recusar (<c>permissao conceder</c>/<c>revogar</c>).</summary>
    public const string ComandoSubstituido = "COMANDO_SUBSTITUIDO";

    /// <summary>Valor de <c>--motivo</c> fora da lista.</summary>
    public const string MotivoDesconhecido = "MOTIVO_DESCONHECIDO";

    /// <summary>
    /// Cria a recusa.
    /// </summary>
    /// <param name="codigo">Código estável escrito no stderr.</param>
    /// <param name="mensagem">Mensagem para o operador.</param>
    public ExcecaoComandoOperacao(string codigo, string mensagem)
        : base(mensagem)
    {
        Codigo = codigo;
    }

    /// <summary>Código estável da recusa.</summary>
    public string Codigo { get; }
}

namespace Platform.Domain.Access;

using System.Text.RegularExpressions;

/// <summary>
/// Catálogo fechado dos perfis de acesso da fundação, declarado em código. Código publicado
/// nunca é reaproveitado nem renomeado sem migração de dados; produto derivado acrescenta perfis
/// no mesmo formato. A conta guarda o código (<c>access.usuarios.CodigoPerfil</c>), não as permissões.
/// </summary>
public static partial class CodigosPerfil
{
    /// <summary>Formato obrigatório do código, também validado por CHECK no banco.</summary>
    public const string PadraoFormato = "^[a-z][a-z0-9-]*$";

    /// <summary>Tamanho máximo do código.</summary>
    public const int TamanhoMaximo = 64;

    /// <summary>Administrador: todo o catálogo efetivo, calculado.</summary>
    public const string Administrador = "administrador";

    /// <summary>Usuário: leitura do próprio contexto e inclusões dos módulos.</summary>
    public const string Usuario = "usuario";

    /// <summary>Perfis da fundação, na ordem de exibição.</summary>
    public static IReadOnlyList<DefinicaoPerfil> Definicoes { get; } =
    [
        new(Administrador, "Administrador", RecebeTodoCatalogo: true, PermissoesFundacao: []),
        new(Usuario, "Usuário", RecebeTodoCatalogo: false, PermissoesFundacao: [CodigosPermissao.FundacaoContextoLer]),
    ];

    /// <summary>Todos os códigos da fundação.</summary>
    public static IReadOnlyList<string> Todos { get; } = Definicoes.Select(d => d.Codigo).ToArray();

    /// <summary>
    /// Indica se o código pertence ao catálogo da fundação (comparação ordinal exata).
    /// </summary>
    /// <param name="codigo">Código a verificar.</param>
    /// <returns><c>true</c> somente para perfil da fundação.</returns>
    public static bool EhConhecido(string? codigo) =>
        codigo is not null && Todos.Contains(codigo, StringComparer.Ordinal);

    /// <summary>
    /// Indica se o código respeita o formato e o tamanho (1–64).
    /// </summary>
    /// <param name="codigo">Código a verificar.</param>
    /// <returns><c>true</c> quando o formato é válido.</returns>
    public static bool FormatoValido(string? codigo) =>
        codigo is { Length: >= 1 and <= TamanhoMaximo } && ExpressaoFormato().IsMatch(codigo);

    [GeneratedRegex(PadraoFormato, RegexOptions.CultureInvariant)]
    private static partial Regex ExpressaoFormato();
}

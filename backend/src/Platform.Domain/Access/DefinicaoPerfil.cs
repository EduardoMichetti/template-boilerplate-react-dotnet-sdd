namespace Platform.Domain.Access;

/// <summary>
/// Perfil de acesso declarado em código. As permissões efetivas são calculadas pela composição:
/// com <paramref name="RecebeTodoCatalogo"/>, todo o catálogo efetivo (fundação + módulos); senão,
/// <paramref name="PermissoesFundacao"/> mais as inclusões declaradas pelos módulos.
/// </summary>
/// <param name="Codigo">Código no formato de <see cref="CodigosPerfil.PadraoFormato"/> (1–64).</param>
/// <param name="Nome">Nome pt-BR exibido pela interface.</param>
/// <param name="RecebeTodoCatalogo">Recebe todo o catálogo efetivo, sem lista.</param>
/// <param name="PermissoesFundacao">Permissões da fundação do perfil, quando não recebe todo o catálogo.</param>
public sealed record DefinicaoPerfil(string Codigo, string Nome, bool RecebeTodoCatalogo, IReadOnlyList<string> PermissoesFundacao);

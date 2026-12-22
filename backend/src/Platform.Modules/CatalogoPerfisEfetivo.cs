namespace Platform.Modules;

using System.Collections.Frozen;
using Platform.Application.Access.Ports;
using Platform.Domain.Access;

/// <summary>
/// Catálogo de perfis efetivo, singleton montado na composição ao lado do
/// <see cref="CatalogoPermissoesEfetivo"/>: perfil que recebe todo o catálogo fica com todas as
/// permissões efetivas; os demais, com as permissões da fundação declaradas e as inclusões dos
/// módulos. Imutável depois da inicialização. Perfil desconhecido = conjunto vazio.
/// </summary>
public sealed class CatalogoPerfisEfetivo : ICatalogoPerfis
{
    private static readonly IReadOnlySet<string> Vazio = FrozenSet<string>.Empty;

    private readonly FrozenDictionary<string, PerfilEfetivo> _porCodigo;
    private readonly FrozenSet<string> _todoCatalogo;

    /// <summary>
    /// Monta o catálogo a partir de declarações já validadas pela composição.
    /// </summary>
    /// <param name="perfis">Perfis declarados em código (fundação e produto).</param>
    /// <param name="catalogoEfetivo">Permissões efetivas (fundação + módulos compostos).</param>
    /// <param name="modulos">Módulos compostos, com as inclusões de perfil.</param>
    public CatalogoPerfisEfetivo(
        IEnumerable<DefinicaoPerfil> perfis,
        IEnumerable<DefinicaoPermissao> catalogoEfetivo,
        IEnumerable<DeclaracaoModulo> modulos)
    {
        ArgumentNullException.ThrowIfNull(perfis);
        ArgumentNullException.ThrowIfNull(catalogoEfetivo);
        ArgumentNullException.ThrowIfNull(modulos);

        _todoCatalogo = catalogoEfetivo.Select(d => d.Codigo).ToFrozenSet(StringComparer.Ordinal);
        List<DeclaracaoModulo> listaModulos = modulos.ToList();
        Perfis = perfis
            .Select(p => new PerfilEfetivo(p.Codigo, p.Nome, PermissoesDe(p, listaModulos)))
            .ToArray();
        _porCodigo = Perfis.ToFrozenDictionary(p => p.Codigo, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public IReadOnlyList<PerfilEfetivo> Perfis { get; }

    /// <inheritdoc />
    public bool Conhece(string? codigo) => codigo is not null && _porCodigo.ContainsKey(codigo);

    /// <inheritdoc />
    public IReadOnlySet<string> PermissoesDo(string? codigo) =>
        codigo is not null && _porCodigo.TryGetValue(codigo, out PerfilEfetivo? perfil) ? perfil.Permissoes : Vazio;

    /// <inheritdoc />
    public bool ContemConjunto(string? codigoAutor, string? codigoAlvo) =>
        PermissoesDo(codigoAlvo).IsSubsetOf(PermissoesDo(codigoAutor));

    /// <inheritdoc />
    public bool EhAdministradorPleno(string? codigo) =>
        Conhece(codigo) && _todoCatalogo.IsSubsetOf(PermissoesDo(codigo));

    private FrozenSet<string> PermissoesDe(DefinicaoPerfil perfil, IReadOnlyList<DeclaracaoModulo> modulos)
    {
        if (perfil.RecebeTodoCatalogo)
        {
            return _todoCatalogo;
        }

        IEnumerable<string> inclusoes = modulos.SelectMany(m =>
            m.InclusoesPerfil is { } mapa && mapa.TryGetValue(perfil.Codigo, out IReadOnlyList<string>? lista) ? lista : []);

        // Só o que pertence ao catálogo efetivo: declaração de perfil fora dele não vira permissão.
        return perfil.PermissoesFundacao.Concat(inclusoes)
            .Where(_todoCatalogo.Contains)
            .ToFrozenSet(StringComparer.Ordinal);
    }
}

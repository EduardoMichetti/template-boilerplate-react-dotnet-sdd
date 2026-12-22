namespace Platform.Application.Access.Ports;

/// <summary>
/// Catálogo de perfis efetivo da instalação: código → nome e conjunto de permissões, calculado
/// na composição a partir dos perfis em código e das inclusões dos módulos. A cada operação, a
/// verificação lê o <c>CodigoPerfil</c> da conta no banco e pergunta aqui; nada é copiado para a
/// sessão. Perfil desconhecido = conjunto vazio.
/// </summary>
public interface ICatalogoPerfis
{
    /// <summary>Perfis efetivos, na ordem de declaração.</summary>
    IReadOnlyList<PerfilEfetivo> Perfis { get; }

    /// <summary>
    /// Indica se o código pertence ao catálogo efetivo (comparação ordinal exata).
    /// </summary>
    /// <param name="codigo">Código do perfil.</param>
    /// <returns><c>true</c> quando conhecido.</returns>
    bool Conhece(string? codigo);

    /// <summary>
    /// Permissões efetivas do perfil.
    /// </summary>
    /// <param name="codigo">Código do perfil.</param>
    /// <returns>Conjunto de permissões; vazio para perfil desconhecido.</returns>
    IReadOnlySet<string> PermissoesDo(string? codigo);

    /// <summary>
    /// Regra de escalada: o conjunto do perfil do autor contém o do perfil-alvo.
    /// </summary>
    /// <param name="codigoAutor">Perfil de quem age.</param>
    /// <param name="codigoAlvo">Perfil atribuído ou perfil atual da conta-alvo.</param>
    /// <returns><c>true</c> quando o autor contém o alvo.</returns>
    bool ContemConjunto(string? codigoAutor, string? codigoAlvo);

    /// <summary>
    /// Regra do "administrador ativo": o conjunto do perfil contém todo o catálogo efetivo.
    /// </summary>
    /// <param name="codigo">Código do perfil.</param>
    /// <returns><c>true</c> quando o perfil tem todas as permissões efetivas.</returns>
    bool EhAdministradorPleno(string? codigo);
}

/// <summary>
/// Perfil do catálogo efetivo.
/// </summary>
/// <param name="Codigo">Código do perfil.</param>
/// <param name="Nome">Nome pt-BR.</param>
/// <param name="Permissoes">Permissões efetivas.</param>
public sealed record PerfilEfetivo(string Codigo, string Nome, IReadOnlySet<string> Permissoes);

namespace Platform.Modules;

using Platform.Domain.Access;

/// <summary>
/// Declaração estática de um módulo de negócio (ADR 0005), conferida na inicialização pelo
/// <see cref="ValidadorComposicaoModulos"/>.
/// </summary>
/// <param name="IdModulo">Id <c>^[a-z][a-z0-9-]{1,31}$</c>, igual no backend, no frontend e na API; os de <see cref="ValidadorComposicaoModulos.IdsReservados"/> são vedados.</param>
/// <param name="Responsabilidade">Capacidade de negócio do módulo (1–500 caracteres).</param>
/// <param name="DadosGerenciados">Dados próprios do módulo; DEVE ser vazia.</param>
/// <param name="ContratosPublicados">Contratos públicos (<c>&lt;id&gt;.&lt;nome&gt;</c>, versão maior ≥ 1).</param>
/// <param name="Dependencias">Contratos exigidos de outros módulos ou da fundação.</param>
/// <param name="Permissoes">Permissões com prefixo <c>&lt;id&gt;.</c> e descrição pt-BR.</param>
/// <param name="InclusoesPerfil">
/// Opcional: código do perfil → permissões do próprio módulo incluídas nele. O Administrador já
/// recebe todo o catálogo e não aceita inclusão; permissão incluída chega a todas as contas do perfil
/// sem migração.
/// </param>
public sealed record DeclaracaoModulo(
    string IdModulo,
    string Responsabilidade,
    IReadOnlyList<string> DadosGerenciados,
    IReadOnlyList<ContratoModulo> ContratosPublicados,
    IReadOnlyList<DependenciaContrato> Dependencias,
    IReadOnlyList<DefinicaoPermissao> Permissoes,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? InclusoesPerfil = null);

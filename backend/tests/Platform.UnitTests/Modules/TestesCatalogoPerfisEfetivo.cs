namespace Platform.UnitTests.Modules;

using Platform.Application.Access.Ports;
using Platform.Domain.Access;
using Platform.Modules;
using Xunit;

/// <summary>
/// Catálogo de perfis efetivo: Administrador recebe todo o catálogo efetivo, calculado;
/// Usuário recebe a leitura do próprio contexto e as inclusões dos módulos; escalada e
/// "administrador ativo" comparam conjuntos, inclusive para perfis que o produto venha a declarar.
/// </summary>
public sealed class TestesCatalogoPerfisEfetivo
{
    private const string PermissaoReservaLer = "reservas.reserva.ler";
    private const string PermissaoReservaGravar = "reservas.reserva.gravar";

    [Fact]
    public void ProdutoSemModulo_PerfisSoComAFundacao()
    {
        // Act
        ICatalogoPerfis perfis = ValidadorComposicaoModulos.Validar([]).Perfis;

        // Assert
        Assert.Equal(CodigosPermissao.Todos.Order(StringComparer.Ordinal), perfis.PermissoesDo(CodigosPerfil.Administrador).Order(StringComparer.Ordinal));
        Assert.Equal([CodigosPermissao.FundacaoContextoLer], perfis.PermissoesDo(CodigosPerfil.Usuario));
    }

    [Fact]
    public void Administrador_RecebeFundacaoEModulosCompostos()
    {
        // Arrange
        DeclaracaoModulo reservas = ModuloReservas(inclusoes: null);

        // Act
        ICatalogoPerfis perfis = ValidadorComposicaoModulos.Validar([reservas]).Perfis;

        // Assert
        IReadOnlySet<string> administrador = perfis.PermissoesDo(CodigosPerfil.Administrador);
        Assert.Superset(CodigosPermissao.Todos.ToHashSet(StringComparer.Ordinal), administrador.ToHashSet(StringComparer.Ordinal));
        Assert.Contains(PermissaoReservaLer, administrador);
        Assert.Contains(PermissaoReservaGravar, administrador);
    }

    [Fact]
    public void Usuario_RecebeAsInclusoesDeclaradasPeloModulo()
    {
        // Arrange
        DeclaracaoModulo reservas = ModuloReservas(inclusoes: new Dictionary<string, IReadOnlyList<string>>
        {
            [CodigosPerfil.Usuario] = [PermissaoReservaLer],
        });

        // Act
        ICatalogoPerfis perfis = ValidadorComposicaoModulos.Validar([reservas]).Perfis;

        // Assert
        Assert.Equal(
            [CodigosPermissao.FundacaoContextoLer, PermissaoReservaLer],
            perfis.PermissoesDo(CodigosPerfil.Usuario).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("gerente")]
    [InlineData("")]
    [InlineData(null)]
    public void CodigoDesconhecido_ConjuntoVazio(string? codigo)
    {
        // Arrange
        ICatalogoPerfis perfis = ValidadorComposicaoModulos.Validar([]).Perfis;

        // Act
        IReadOnlySet<string> permissoes = perfis.PermissoesDo(codigo);

        // Assert
        Assert.Empty(permissoes);
        Assert.False(perfis.Conhece(codigo));
    }

    [Fact]
    public void Perfis_PublicadosNaOrdemDoCatalogoComNomes()
    {
        // Act
        ICatalogoPerfis perfis = ValidadorComposicaoModulos.Validar([]).Perfis;

        // Assert
        Assert.Equal(
            [(CodigosPerfil.Administrador, "Administrador"), (CodigosPerfil.Usuario, "Usuário")],
            perfis.Perfis.Select(p => (p.Codigo, p.Nome)));
    }

    [Theory]
    [InlineData("administrador", "usuario", true)]
    [InlineData("administrador", "administrador", true)]
    [InlineData("usuario", "usuario", true)]
    [InlineData("usuario", "administrador", false)]
    [InlineData("desconhecido", "usuario", false)]
    public void Escalada_AutorPrecisaConterOConjuntoDoAlvo(string autor, string alvo, bool contem)
    {
        // Arrange
        ICatalogoPerfis perfis = ValidadorComposicaoModulos.Validar([ModuloReservas(inclusoes: null)]).Perfis;

        // Act
        bool resultado = perfis.ContemConjunto(autor, alvo);

        // Assert
        Assert.Equal(contem, resultado);
    }

    [Fact]
    public void AdministradorAtivo_SoPerfilComTodoOCatalogo()
    {
        // Arrange
        ICatalogoPerfis perfis = ValidadorComposicaoModulos.Validar([ModuloReservas(inclusoes: null)]).Perfis;

        // Act e Assert
        Assert.True(perfis.EhAdministradorPleno(CodigosPerfil.Administrador));
        Assert.False(perfis.EhAdministradorPleno(CodigosPerfil.Usuario));
        Assert.False(perfis.EhAdministradorPleno("desconhecido"));
    }

    [Fact]
    public void PerfilHipoteticoComTudo_ContaComoAdministradorESemEscalada()
    {
        // Arrange
        DeclaracaoModulo reservas = ModuloReservas(inclusoes: null);
        CatalogoPermissoesEfetivo catalogo = ValidadorComposicaoModulos.Validar([reservas]);
        DefinicaoPerfil supervisor = new(
            "supervisor",
            "Supervisor",
            RecebeTodoCatalogo: false,
            PermissoesFundacao: CodigosPermissao.Todos);
        CatalogoPerfisEfetivo perfis = new(
            [.. CodigosPerfil.Definicoes, supervisor],
            catalogo.Definicoes,
            [reservas with { InclusoesPerfil = new Dictionary<string, IReadOnlyList<string>> { ["supervisor"] = [PermissaoReservaLer, PermissaoReservaGravar] } }]);

        // Act
        bool supervisorEhAdministrador = perfis.EhAdministradorPleno("supervisor");
        bool supervisorAtribuiAdministrador = perfis.ContemConjunto("supervisor", CodigosPerfil.Administrador);
        bool administradorAtribuiSupervisor = perfis.ContemConjunto(CodigosPerfil.Administrador, "supervisor");

        // Assert
        Assert.True(supervisorEhAdministrador);
        Assert.True(supervisorAtribuiAdministrador);
        Assert.True(administradorAtribuiSupervisor);
    }

    [Fact]
    public void PerfilHipoteticoParcial_NaoContaComoAdministradorENaoAtribuiAdministrador()
    {
        // Arrange
        CatalogoPermissoesEfetivo catalogo = ValidadorComposicaoModulos.Validar([]);
        DefinicaoPerfil auditor = new(
            "auditor",
            "Auditor",
            RecebeTodoCatalogo: false,
            PermissoesFundacao: [CodigosPermissao.FundacaoContextoLer, CodigosPermissao.FundacaoContasLer]);
        CatalogoPerfisEfetivo perfis = new([.. CodigosPerfil.Definicoes, auditor], catalogo.Definicoes, []);

        // Act e Assert
        Assert.False(perfis.EhAdministradorPleno("auditor"));
        Assert.False(perfis.ContemConjunto("auditor", CodigosPerfil.Administrador));
        Assert.True(perfis.ContemConjunto("auditor", CodigosPerfil.Usuario));
    }

    private static DeclaracaoModulo ModuloReservas(IReadOnlyDictionary<string, IReadOnlyList<string>>? inclusoes) =>
        new(
            IdModulo: "reservas",
            Responsabilidade: "Módulo sintético de reservas.",
            DadosGerenciados: [],
            ContratosPublicados: [],
            Dependencias: [new DependenciaContrato(ContratoFundacaoAutorizacao.Id, 1)],
            Permissoes:
            [
                new DefinicaoPermissao(PermissaoReservaLer, "Ler reservas"),
                new DefinicaoPermissao(PermissaoReservaGravar, "Gravar reservas"),
            ],
            InclusoesPerfil: inclusoes);
}

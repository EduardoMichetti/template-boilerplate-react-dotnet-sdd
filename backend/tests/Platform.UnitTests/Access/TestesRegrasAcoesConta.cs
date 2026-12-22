namespace Platform.UnitTests.Access;

using Platform.Application.Access;
using Platform.Application.Access.Accounts;
using Platform.Application.Access.Ports;
using Platform.Domain.Access;
using Platform.Domain.Results;
using Xunit;

/// <summary>
/// Ordem que decide o código quando várias regras se
/// aplicam, escalada por comparação de conjuntos (inclusive com um perfil futuro de teste) e
/// <c>availableActions</c>.
/// </summary>
public sealed class TestesRegrasAcoesConta
{
    private const string PermissaoModulo = "reservas.reserva.gravar";

    /// <summary>Perfil futuro de teste: administra contas sem conter o catálogo inteiro.</summary>
    private const string Gestor = "gestor";

    private const string Auditor = "auditor";

    private static readonly Guid IdAutor = Guid.Parse("01900000-0000-7000-8000-000000000001");
    private static readonly Guid IdAlvo = Guid.Parse("01900000-0000-7000-8000-000000000002");

    private static readonly AcaoConta[] TodasAcoes = Enum.GetValues<AcaoConta>();

    [Fact]
    public void Ordem_PropriaContaPrevaleceSobreAsDemais()
    {
        // Arrange
        RegrasAcoesConta regras = Regras();
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Administrador) with
        {
            IdUsuario = IdAutor,
            ContaSuporte = true,
            Desativada = true,
            PrimeiroAcessoConcluido = true,
        };

        // Act
        Erro? erro = regras.Verificar(Autor(Gestor), alvo, AcaoConta.CorrigirDados);

        // Assert
        Assert.Equal(ErrosConta.PropriaAcaoVedada, erro);
    }

    [Fact]
    public void Ordem_SuporteAntesDeEscaladaEDesativada()
    {
        // Arrange
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Administrador) with { ContaSuporte = true, Desativada = true };

        // Act
        Erro? erro = Regras().Verificar(Autor(Gestor), alvo, AcaoConta.RedefinirSenha);

        // Assert
        Assert.Equal(ErrosConta.SuporteProtegida, erro);
    }

    [Theory]
    [InlineData(AcaoConta.CorrigirDados)]
    [InlineData(AcaoConta.TrocarPerfil)]
    [InlineData(AcaoConta.Reativar)]
    [InlineData(AcaoConta.RedefinirSenha)]
    [InlineData(AcaoConta.EncerrarSessoes)]
    public void Suporte_AcoesVedadas(AcaoConta acao)
    {
        // Arrange
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Administrador) with { ContaSuporte = true };

        // Act
        Erro? erro = Regras().Verificar(Autor(CodigosPerfil.Administrador), alvo, acao, CodigosPerfil.Usuario);

        // Assert
        Assert.Equal(ErrosConta.SuporteProtegida, erro);
    }

    [Theory]
    [InlineData(AcaoConta.Bloquear)]
    [InlineData(AcaoConta.Desativar)]
    public void Suporte_BloquearEDesativarPassam(AcaoConta acao)
    {
        // Arrange
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Administrador) with { ContaSuporte = true };

        // Act
        Erro? erro = Regras().Verificar(Autor(CodigosPerfil.Administrador), alvo, acao);

        // Assert
        Assert.Null(erro);
    }

    [Fact]
    public void Escalada_PerfilAtualDaContaAlvoComPermissaoQueOAutorNaoTem()
    {
        // Arrange
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Administrador) with { Desativada = true };

        // Act
        Erro? erro = Regras().Verificar(Autor(Gestor), alvo, AcaoConta.Reativar);

        // Assert
        Assert.Equal(ErrosConta.EscaladaVedada, erro);
    }

    [Fact]
    public void Escalada_PerfilNovoComPermissaoQueOAutorNaoTem()
    {
        // Act
        Erro? erro = Regras().Verificar(Autor(Gestor), Alvo(CodigosPerfil.Usuario), AcaoConta.TrocarPerfil, CodigosPerfil.Administrador);

        // Assert
        Assert.Equal(ErrosConta.EscaladaVedada, erro);
    }

    [Fact]
    public void Escalada_PerfilFuturoContidoNoAutorPassa()
    {
        // Act
        Erro? paraAuditor = Regras().Verificar(Autor(Gestor), Alvo(CodigosPerfil.Usuario), AcaoConta.TrocarPerfil, Auditor);
        Erro? paraGestor = Regras().Verificar(Autor(Gestor), Alvo(Auditor), AcaoConta.TrocarPerfil, Gestor);

        // Assert
        Assert.Null(paraAuditor);
        Assert.Null(paraGestor);
    }

    [Fact]
    public void Ordem_EscaladaAntesDePerfilDesconhecido()
    {
        // Act
        Erro? escalada = Regras().Verificar(Autor(Gestor), Alvo(CodigosPerfil.Administrador), AcaoConta.TrocarPerfil, "perfil-removido");
        Erro? desconhecido = Regras().Verificar(Autor(Gestor), Alvo(CodigosPerfil.Usuario), AcaoConta.TrocarPerfil, "perfil-removido");

        // Assert
        Assert.Equal(ErrosConta.EscaladaVedada, escalada);
        Assert.Equal(ErrosConta.PerfilDesconhecido, desconhecido);
    }

    [Fact]
    public void Ordem_PerfilDesconhecidoAntesDeDesativada()
    {
        // Arrange
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Usuario) with { Desativada = true };

        // Act
        Erro? erro = Regras().Verificar(Autor(CodigosPerfil.Administrador), alvo, AcaoConta.TrocarPerfil, "perfil-removido");

        // Assert
        Assert.Equal(ErrosConta.PerfilDesconhecido, erro);
    }

    [Theory]
    [InlineData(AcaoConta.CorrigirDados)]
    [InlineData(AcaoConta.TrocarPerfil)]
    [InlineData(AcaoConta.Bloquear)]
    [InlineData(AcaoConta.Desbloquear)]
    [InlineData(AcaoConta.Desativar)]
    [InlineData(AcaoConta.RedefinirSenha)]
    [InlineData(AcaoConta.EncerrarSessoes)]
    public void Desativada_TodaAcaoMenosReativar_ContaDesativada(AcaoConta acao)
    {
        // Arrange
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Usuario) with { Desativada = true, BloqueioAdministrativo = true };

        // Act
        Erro? erro = Regras().Verificar(Autor(CodigosPerfil.Administrador), alvo, acao, Auditor);

        // Assert
        Assert.Equal(ErrosConta.Desativada, erro);
    }

    [Fact]
    public void SituacaoJaAplicada_PorAcao()
    {
        // Arrange
        RegrasAcoesConta regras = Regras();
        AutorAcaoConta autor = Autor(CodigosPerfil.Administrador);
        AlvoAcaoConta ativa = Alvo(CodigosPerfil.Usuario);

        // Act
        Erro? mesmoPerfil = regras.Verificar(autor, ativa, AcaoConta.TrocarPerfil, CodigosPerfil.Usuario);
        Erro? jaBloqueada = regras.Verificar(autor, ativa with { BloqueioAdministrativo = true }, AcaoConta.Bloquear);
        Erro? semBloqueio = regras.Verificar(autor, ativa, AcaoConta.Desbloquear);
        Erro? jaAtiva = regras.Verificar(autor, ativa, AcaoConta.Reativar);

        // Assert
        Assert.Equal(ErrosConta.SituacaoJaAplicada, mesmoPerfil);
        Assert.Equal(ErrosConta.SituacaoJaAplicada, jaBloqueada);
        Assert.Equal(ErrosConta.SituacaoJaAplicada, semBloqueio);
        Assert.Equal(ErrosConta.SituacaoJaAplicada, jaAtiva);
    }

    [Fact]
    public void Desbloquear_ComBloqueioTemporarioOuAdministrativoPassa()
    {
        // Arrange
        AutorAcaoConta autor = Autor(CodigosPerfil.Administrador);
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Usuario);

        // Act
        Erro? temporario = Regras().Verificar(autor, alvo with { BloqueioTemporario = true }, AcaoConta.Desbloquear);
        Erro? administrativo = Regras().Verificar(autor, alvo with { BloqueioAdministrativo = true }, AcaoConta.Desbloquear);

        // Assert
        Assert.Null(temporario);
        Assert.Null(administrativo);
    }

    [Fact]
    public void CorrigirDados_DepoisDoPrimeiroAcesso_PrimeiroAcessoConcluido()
    {
        // Arrange
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Usuario) with { PrimeiroAcessoConcluido = true };

        // Act
        Erro? depois = Regras().Verificar(Autor(CodigosPerfil.Administrador), alvo, AcaoConta.CorrigirDados);
        Erro? antes = Regras().Verificar(Autor(CodigosPerfil.Administrador), alvo with { PrimeiroAcessoConcluido = false }, AcaoConta.CorrigirDados);

        // Assert
        Assert.Equal(ErrosConta.PrimeiroAcessoConcluido, depois);
        Assert.Null(antes);
    }

    [Fact]
    public void Criacao_EscaladaAntesDePerfilDesconhecido()
    {
        // Act
        Erro? escalada = Regras().VerificarCriacao(Autor(Gestor), CodigosPerfil.Administrador);
        Erro? desconhecido = Regras().VerificarCriacao(Autor(Gestor), "perfil-removido");
        Erro? permitida = Regras().VerificarCriacao(Autor(Gestor), Auditor);

        // Assert
        Assert.Equal(ErrosConta.EscaladaVedada, escalada);
        Assert.Equal(ErrosConta.PerfilDesconhecido, desconhecido);
        Assert.Null(permitida);
    }

    [Fact]
    public void AcoesDisponiveis_SemPermissaoDeGerenciar_Nenhuma()
    {
        // Act
        IReadOnlyList<AcaoConta> acoes = Regras().AcoesDisponiveis(Autor(Auditor), Alvo(CodigosPerfil.Usuario));

        // Assert
        Assert.Empty(acoes);
    }

    [Fact]
    public void AcoesDisponiveis_PropriaConta_Nenhuma()
    {
        // Arrange
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Administrador) with { IdUsuario = IdAutor };

        // Act
        IReadOnlyList<AcaoConta> acoes = Regras().AcoesDisponiveis(Autor(CodigosPerfil.Administrador), alvo);

        // Assert
        Assert.Empty(acoes);
    }

    [Fact]
    public void AcoesDisponiveis_ContaAtivaAntesDoPrimeiroAcesso_TodasMenosDesbloquearEReativar()
    {
        // Act
        IReadOnlyList<AcaoConta> acoes = Regras().AcoesDisponiveis(Autor(CodigosPerfil.Administrador), Alvo(CodigosPerfil.Usuario));

        // Assert
        Assert.Equal(
            [AcaoConta.CorrigirDados, AcaoConta.TrocarPerfil, AcaoConta.Bloquear, AcaoConta.Desativar, AcaoConta.RedefinirSenha, AcaoConta.EncerrarSessoes],
            acoes);
    }

    [Fact]
    public void AcoesDisponiveis_DepoisDoPrimeiroAcessoComBloqueioTemporario_SemCorrecaoComDesbloqueio()
    {
        // Arrange
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Usuario) with { PrimeiroAcessoConcluido = true, BloqueioTemporario = true };

        // Act
        IReadOnlyList<AcaoConta> acoes = Regras().AcoesDisponiveis(Autor(CodigosPerfil.Administrador), alvo);

        // Assert
        Assert.Equal(
            [AcaoConta.TrocarPerfil, AcaoConta.Bloquear, AcaoConta.Desbloquear, AcaoConta.Desativar, AcaoConta.RedefinirSenha, AcaoConta.EncerrarSessoes],
            acoes);
    }

    [Fact]
    public void AcoesDisponiveis_BloqueioAdministrativo_DesbloquearSemBloquear()
    {
        // Arrange
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Usuario) with { PrimeiroAcessoConcluido = true, BloqueioAdministrativo = true };

        // Act
        IReadOnlyList<AcaoConta> acoes = Regras().AcoesDisponiveis(Autor(CodigosPerfil.Administrador), alvo);

        // Assert
        Assert.Contains(AcaoConta.Desbloquear, acoes);
        Assert.DoesNotContain(AcaoConta.Bloquear, acoes);
    }

    [Fact]
    public void AcoesDisponiveis_Suporte_SoBloquearDesbloquearEDesativar()
    {
        // Arrange
        AlvoAcaoConta ativa = Alvo(CodigosPerfil.Administrador) with { ContaSuporte = true, PrimeiroAcessoConcluido = true };

        // Act
        IReadOnlyList<AcaoConta> semBloqueio = Regras().AcoesDisponiveis(Autor(CodigosPerfil.Administrador), ativa);
        IReadOnlyList<AcaoConta> bloqueada = Regras().AcoesDisponiveis(Autor(CodigosPerfil.Administrador), ativa with { BloqueioAdministrativo = true });
        IReadOnlyList<AcaoConta> desativada = Regras().AcoesDisponiveis(Autor(CodigosPerfil.Administrador), ativa with { Desativada = true });

        // Assert
        Assert.Equal([AcaoConta.Bloquear, AcaoConta.Desativar], semBloqueio);
        Assert.Equal([AcaoConta.Desbloquear, AcaoConta.Desativar], bloqueada);
        Assert.Empty(desativada);
    }

    [Fact]
    public void AcoesDisponiveis_Desativada_SoReativar()
    {
        // Arrange
        AlvoAcaoConta alvo = Alvo(CodigosPerfil.Usuario) with { Desativada = true, BloqueioAdministrativo = true };

        // Act
        IReadOnlyList<AcaoConta> acoes = Regras().AcoesDisponiveis(Autor(CodigosPerfil.Administrador), alvo);

        // Assert
        Assert.Equal([AcaoConta.Reativar], acoes);
    }

    [Fact]
    public void AcoesDisponiveis_EscaladaSobreAContaAlvo_Nenhuma()
    {
        // Act
        IReadOnlyList<AcaoConta> acoes = Regras().AcoesDisponiveis(Autor(Gestor), Alvo(CodigosPerfil.Administrador));

        // Assert
        Assert.Empty(acoes);
    }

    [Fact]
    public void AcoesDisponiveis_TrocarPerfilSoComPerfilAtribuivelDiferente()
    {
        // Arrange: catálogo sem perfil que o gestor contenha além do próprio.
        RegrasAcoesConta regras = new(new CatalogoPerfisTeste(new Dictionary<string, string[]>
        {
            [CodigosPerfil.Administrador] = Administrador(),
            [Gestor] = PermissoesGestor(),
        }));

        // Act
        IReadOnlyList<AcaoConta> semOpcao = regras.AcoesDisponiveis(Autor(Gestor), Alvo(Gestor));
        IReadOnlyList<AcaoConta> comOpcao = Regras().AcoesDisponiveis(Autor(Gestor), Alvo(Gestor));

        // Assert
        Assert.DoesNotContain(AcaoConta.TrocarPerfil, semOpcao);
        Assert.Contains(AcaoConta.TrocarPerfil, comOpcao);
    }

    [Fact]
    public void AcoesDisponiveis_CoincidemComVerificar()
    {
        // Arrange
        RegrasAcoesConta regras = Regras();
        AutorAcaoConta autor = Autor(CodigosPerfil.Administrador);
        AlvoAcaoConta[] alvos =
        [
            Alvo(CodigosPerfil.Usuario),
            Alvo(Auditor) with { PrimeiroAcessoConcluido = true, BloqueioTemporario = true },
            Alvo(CodigosPerfil.Administrador) with { BloqueioAdministrativo = true },
            Alvo(CodigosPerfil.Usuario) with { Desativada = true },
        ];

        // Act + Assert: toda ação listada passa em Verificar (com um perfil novo diferente na troca).
        foreach (AlvoAcaoConta alvo in alvos)
        {
            IReadOnlyList<AcaoConta> acoes = regras.AcoesDisponiveis(autor, alvo);
            foreach (AcaoConta acao in TodasAcoes.Where(a => a != AcaoConta.TrocarPerfil))
            {
                Assert.Equal(acoes.Contains(acao), regras.Verificar(autor, alvo, acao) is null);
            }
        }
    }

    private static RegrasAcoesConta Regras() =>
        new(new CatalogoPerfisTeste(new Dictionary<string, string[]>
        {
            [CodigosPerfil.Administrador] = Administrador(),
            [CodigosPerfil.Usuario] = [CodigosPermissao.FundacaoContextoLer],
            [Gestor] = PermissoesGestor(),
            [Auditor] = [CodigosPermissao.FundacaoContextoLer, CodigosPermissao.FundacaoContasLer],
        }));

    private static string[] Administrador() => [.. CodigosPermissao.Todos, PermissaoModulo];

    private static string[] PermissoesGestor() =>
        [CodigosPermissao.FundacaoContextoLer, CodigosPermissao.FundacaoContasLer, CodigosPermissao.FundacaoContasGerenciar];

    private static AutorAcaoConta Autor(string perfil) => new(IdAutor, perfil);

    private static AlvoAcaoConta Alvo(string perfil) =>
        new(IdAlvo, perfil, ContaSuporte: false, Desativada: false, BloqueioAdministrativo: false, BloqueioTemporario: false, PrimeiroAcessoConcluido: false);

    /// <summary>Catálogo de perfis em memória: comparação de conjuntos como a do catálogo efetivo.</summary>
    private sealed class CatalogoPerfisTeste(IReadOnlyDictionary<string, string[]> perfis) : ICatalogoPerfis
    {
        private readonly HashSet<string> _todas = perfis.Values.SelectMany(p => p).ToHashSet(StringComparer.Ordinal);

        public IReadOnlyList<PerfilEfetivo> Perfis =>
            [.. perfis.Select(p => new PerfilEfetivo(p.Key, p.Key, p.Value.ToHashSet(StringComparer.Ordinal)))];

        public bool Conhece(string? codigo) => codigo is not null && perfis.ContainsKey(codigo);

        public IReadOnlySet<string> PermissoesDo(string? codigo) =>
            codigo is not null && perfis.TryGetValue(codigo, out string[]? permissoes)
                ? permissoes.ToHashSet(StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);

        public bool ContemConjunto(string? codigoAutor, string? codigoAlvo) =>
            PermissoesDo(codigoAutor).IsSupersetOf(PermissoesDo(codigoAlvo));

        public bool EhAdministradorPleno(string? codigo) => PermissoesDo(codigo).IsSupersetOf(_todas);
    }
}

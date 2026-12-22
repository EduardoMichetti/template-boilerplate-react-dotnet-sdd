namespace Platform.UnitTests.Access;

using FluentValidation;
using FluentValidation.TestHelper;
using Platform.Application.Access.Accounts;
using Platform.Application.Validation;
using Xunit;

/// <summary>
/// Formato das requisições de contas, sem banco nem relógio, com chaves
/// camelCase do contrato e mensagens que não ecoam o valor recebido.
/// </summary>
public sealed class TestesValidadoresContas
{
    private const string SenhaValida = "Provisoria#2026a";
    private readonly ValidadorRequisicaoCriarConta _criar = new();
    private readonly ValidadorRequisicaoCorrigirConta _corrigir = new();
    private readonly ValidadorRequisicaoTrocarPerfilConta _trocarPerfil = new();
    private readonly ValidadorRequisicaoMotivoSituacaoConta _motivo = new();
    private readonly ValidadorRequisicaoSenhaProvisoria _senha = new();
    private readonly ValidadorRequisicaoListarContas _listar = new();

    static TestesValidadoresContas()
    {
        // Antes de construir qualquer validador: o nome da propriedade é fixado na criação da regra.
        ValidatorOptions.Global.PropertyNameResolver = ResolvedorNomePropriedadeJson.Resolver;
    }

    [Fact]
    public void Criar_Valida_SemErros()
    {
        // Act
        TestValidationResult<RequisicaoCriarConta> resultado = _criar.TestValidate(Criacao());

        // Assert
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Criar_NomeVazio_ErroNoCampo(string nome)
    {
        // Act
        TestValidationResult<RequisicaoCriarConta> resultado = _criar.TestValidate(Criacao(nome: nome));

        // Assert
        Assert.Equal("displayName", Assert.Single(resultado.Errors).PropertyName);
    }

    [Fact]
    public void Criar_NomeAte120DepoisDeAparar()
    {
        // Act
        TestValidationResult<RequisicaoCriarConta> limite = _criar.TestValidate(Criacao(nome: $"  {new string('n', 120)}  "));
        TestValidationResult<RequisicaoCriarConta> acima = _criar.TestValidate(Criacao(nome: new string('n', 121)));

        // Assert
        limite.ShouldNotHaveAnyValidationErrors();
        Assert.Equal("displayName", Assert.Single(acima.Errors).PropertyName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("sem-arroba")]
    [InlineData("dois@@exemplo.test")]
    [InlineData("com espaco@exemplo.test")]
    [InlineData("@exemplo.test")]
    [InlineData("pessoa@")]
    [InlineData("pessoa@semponto")]
    public void Criar_EmailForaDoFormato_ErroNoCampoSemEcoar(string email)
    {
        // Act
        TestValidationResult<RequisicaoCriarConta> resultado = _criar.TestValidate(Criacao(email: email));

        // Assert
        FluentValidation.Results.ValidationFailure erro = Assert.Single(resultado.Errors);
        Assert.Equal("email", erro.PropertyName);
        Assert.DoesNotContain(email.Length == 0 ? "\u0000" : email, erro.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Criar_EmailAparadoAte254()
    {
        // Arrange
        string limite = $"{new string('a', 64)}@{new string('b', 184)}.test";
        string acima = $"{new string('a', 64)}@{new string('b', 185)}.test";

        // Act
        TestValidationResult<RequisicaoCriarConta> noLimite = _criar.TestValidate(Criacao(email: $"  {limite}  "));
        TestValidationResult<RequisicaoCriarConta> foraDoLimite = _criar.TestValidate(Criacao(email: acima));

        // Assert
        Assert.Equal(254, limite.Length);
        noLimite.ShouldNotHaveAnyValidationErrors();
        Assert.Equal("email", Assert.Single(foraDoLimite.Errors).PropertyName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Administrador")]
    [InlineData("1perfil")]
    [InlineData("perfil_com_sublinhado")]
    public void Criar_PerfilForaDoFormato_ErroNoCampo(string perfil)
    {
        // Act
        TestValidationResult<RequisicaoCriarConta> resultado = _criar.TestValidate(Criacao(perfil: perfil));

        // Assert
        Assert.Equal("profile", Assert.Single(resultado.Errors).PropertyName);
    }

    [Fact]
    public void Criar_PerfilDesconhecidoNoFormato_PassaParaARegra()
    {
        // Act
        TestValidationResult<RequisicaoCriarConta> resultado = _criar.TestValidate(Criacao(perfil: "perfil-removido"));

        // Assert
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("Curta#1a")]
    [InlineData("semmaiuscula#2026")]
    [InlineData("SEMMINUSCULA#2026")]
    [InlineData("SemDigito#Abcdef")]
    [InlineData("SemSimbolo2026ab")]
    public void Criar_SenhaForaDaPolitica_ErroNoCampoSemEcoar(string senha)
    {
        // Act
        TestValidationResult<RequisicaoCriarConta> resultado = _criar.TestValidate(Criacao(senha: senha));

        // Assert
        FluentValidation.Results.ValidationFailure erro = Assert.Single(resultado.Errors);
        Assert.Equal("password", erro.PropertyName);
        Assert.DoesNotContain(senha, erro.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Corrigir_SemNenhumCampo_ErroGeral()
    {
        // Act
        TestValidationResult<RequisicaoCorrigirConta> resultado = _corrigir.TestValidate(new RequisicaoCorrigirConta());

        // Assert
        Assert.Single(resultado.Errors);
    }

    [Fact]
    public void Corrigir_SoNomeOuSoEmail_Valida()
    {
        // Act
        TestValidationResult<RequisicaoCorrigirConta> nome = _corrigir.TestValidate(new RequisicaoCorrigirConta { NomeExibicao = "Nome Novo" });
        TestValidationResult<RequisicaoCorrigirConta> email = _corrigir.TestValidate(new RequisicaoCorrigirConta { Email = "novo@exemplo.test" });

        // Assert
        nome.ShouldNotHaveAnyValidationErrors();
        email.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Corrigir_CamposPresentesValidados()
    {
        // Act
        TestValidationResult<RequisicaoCorrigirConta> resultado = _corrigir.TestValidate(
            new RequisicaoCorrigirConta { NomeExibicao = " ", Email = "invalido" });

        // Assert
        Assert.Equal(["displayName", "email"], resultado.Errors.Select(e => e.PropertyName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TrocarPerfil_FormatoDoCodigo()
    {
        // Act
        TestValidationResult<RequisicaoTrocarPerfilConta> valida = _trocarPerfil.TestValidate(new RequisicaoTrocarPerfilConta { Perfil = "usuario" });
        TestValidationResult<RequisicaoTrocarPerfilConta> invalida = _trocarPerfil.TestValidate(new RequisicaoTrocarPerfilConta { Perfil = new string('a', 65) });

        // Assert
        valida.ShouldNotHaveAnyValidationErrors();
        Assert.Equal("profile", Assert.Single(invalida.Errors).PropertyName);
    }

    [Theory]
    [InlineData("dismissal")]
    [InlineData("leave")]
    [InlineData("suspectedMisuse")]
    [InlineData("other")]
    public void Motivo_ValoresDoContrato(string motivo)
    {
        // Act
        TestValidationResult<RequisicaoMotivoSituacaoConta> resultado = _motivo.TestValidate(new RequisicaoMotivoSituacaoConta { Motivo = motivo });

        // Assert
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("desligamento")]
    [InlineData("Dismissal")]
    public void Motivo_ObrigatorioESoOsQuatroValores(string motivo)
    {
        // Act
        TestValidationResult<RequisicaoMotivoSituacaoConta> resultado = _motivo.TestValidate(new RequisicaoMotivoSituacaoConta { Motivo = motivo });

        // Assert
        Assert.Equal("reason", Assert.Single(resultado.Errors).PropertyName);
    }

    [Fact]
    public void SenhaProvisoria_Politica()
    {
        // Act
        TestValidationResult<RequisicaoSenhaProvisoria> valida = _senha.TestValidate(new RequisicaoSenhaProvisoria { Senha = SenhaValida });
        TestValidationResult<RequisicaoSenhaProvisoria> invalida = _senha.TestValidate(new RequisicaoSenhaProvisoria { Senha = "fraca" });

        // Assert
        valida.ShouldNotHaveAnyValidationErrors();
        Assert.Equal("password", Assert.Single(invalida.Errors).PropertyName);
    }

    [Fact]
    public void Listar_SemParametros_Valida()
    {
        // Act
        TestValidationResult<RequisicaoListarContas> resultado = _listar.TestValidate(new RequisicaoListarContas());

        // Assert
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Listar_ValoresDoContrato_Valida()
    {
        // Arrange
        RequisicaoListarContas requisicao = new()
        {
            Busca = "ana",
            Situacao = "blocked",
            Perfil = "administrador",
            UltimoAcesso = "over90",
            Ordem = "lastAccess",
            Pagina = "100000",
            TamanhoPagina = "100",
        };

        // Act
        TestValidationResult<RequisicaoListarContas> resultado = _listar.TestValidate(requisicao);

        // Assert
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("search", "")]
    [InlineData("status", "bloqueada")]
    [InlineData("profile", "Administrador")]
    [InlineData("lastAccess", "over60")]
    [InlineData("sort", "email")]
    [InlineData("page", "0")]
    [InlineData("page", "100001")]
    [InlineData("page", "um")]
    [InlineData("pageSize", "0")]
    [InlineData("pageSize", "101")]
    [InlineData("pageSize", "1.5")]
    public void Listar_ParametroForaDoContrato_ErroNoCampo(string campo, string valor)
    {
        // Arrange
        RequisicaoListarContas requisicao = campo switch
        {
            "search" => new() { Busca = valor },
            "status" => new() { Situacao = valor },
            "profile" => new() { Perfil = valor },
            "lastAccess" => new() { UltimoAcesso = valor },
            "sort" => new() { Ordem = valor },
            "page" => new() { Pagina = valor },
            _ => new() { TamanhoPagina = valor },
        };

        // Act
        TestValidationResult<RequisicaoListarContas> resultado = _listar.TestValidate(requisicao);

        // Assert
        Assert.Equal(campo, Assert.Single(resultado.Errors).PropertyName);
    }

    [Fact]
    public void Listar_BuscaAte120()
    {
        // Act
        TestValidationResult<RequisicaoListarContas> limite = _listar.TestValidate(new RequisicaoListarContas { Busca = new string('b', 120) });
        TestValidationResult<RequisicaoListarContas> acima = _listar.TestValidate(new RequisicaoListarContas { Busca = new string('b', 121) });

        // Assert
        limite.ShouldNotHaveAnyValidationErrors();
        Assert.Equal("search", Assert.Single(acima.Errors).PropertyName);
    }

    private static RequisicaoCriarConta Criacao(
        string nome = "Pessoa Nova",
        string email = "pessoa.nova@exemplo.test",
        string perfil = "usuario",
        string senha = SenhaValida) =>
        new() { NomeExibicao = nome, Email = email, Perfil = perfil, Senha = senha };
}

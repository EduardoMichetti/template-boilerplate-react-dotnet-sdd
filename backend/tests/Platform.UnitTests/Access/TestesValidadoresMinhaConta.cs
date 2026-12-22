namespace Platform.UnitTests.Access;

using FluentValidation;
using FluentValidation.Results;
using FluentValidation.TestHelper;
using Platform.Application.Access.Accounts;
using Platform.Application.Validation;
using Xunit;

/// <summary>
/// Formato das requisições da própria conta, sem banco nem relógio, com chaves
/// camelCase do contrato e mensagens que não ecoam o valor recebido.
/// </summary>
public sealed class TestesValidadoresMinhaConta
{
    private const string SenhaValida = "SenhaValida123!";
    private readonly ValidadorRequisicaoTrocarPropriaSenha _validadorSenha = new();
    private readonly ValidadorRequisicaoAtualizarMinhaConta _validadorConta = new();
    private readonly ValidadorRequisicaoPreferenciaTema _validadorTema = new();

    static TestesValidadoresMinhaConta()
    {
        // Antes de construir qualquer validador: o nome da propriedade é fixado na criação da regra.
        ValidatorOptions.Global.PropertyNameResolver = ResolvedorNomePropriedadeJson.Resolver;
    }

    [Fact]
    public void TrocarPropriaSenha_Valida_SemErros()
    {
        // Arrange
        RequisicaoTrocarPropriaSenha requisicao = new() { SenhaAtual = "qualquer", NovaSenha = SenhaValida };

        // Act
        TestValidationResult<RequisicaoTrocarPropriaSenha> resultado = _validadorSenha.TestValidate(requisicao);

        // Assert
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void TrocarPropriaSenha_SenhaAtualObrigatoria(string? senhaAtual)
    {
        // Arrange
        RequisicaoTrocarPropriaSenha requisicao = new() { SenhaAtual = senhaAtual!, NovaSenha = SenhaValida };

        // Act
        TestValidationResult<RequisicaoTrocarPropriaSenha> resultado = _validadorSenha.TestValidate(requisicao);

        // Assert
        Assert.Equal("currentPassword", Assert.Single(resultado.Errors).PropertyName);
    }

    [Fact]
    public void TrocarPropriaSenha_SenhaAtualAte128()
    {
        // Arrange
        RequisicaoTrocarPropriaSenha limite = new() { SenhaAtual = new string('a', 128), NovaSenha = SenhaValida };
        RequisicaoTrocarPropriaSenha acima = new() { SenhaAtual = new string('a', 129), NovaSenha = SenhaValida };

        // Act + Assert
        _validadorSenha.TestValidate(limite).ShouldNotHaveAnyValidationErrors();
        _validadorSenha.TestValidate(acima).ShouldHaveValidationErrorFor("currentPassword");
    }

    [Theory]
    [InlineData("Curta1!")]
    [InlineData("semmaiuscula123!")]
    [InlineData("SEMMINUSCULA123!")]
    [InlineData("SemDigitoAqui!!")]
    [InlineData("SemSimbolo12345")]
    [InlineData("")]
    public void TrocarPropriaSenha_NovaForaDaPolitica_ErroNoCampoSemEcoar(string novaSenha)
    {
        // Arrange
        RequisicaoTrocarPropriaSenha requisicao = new() { SenhaAtual = "qualquer", NovaSenha = novaSenha };

        // Act
        TestValidationResult<RequisicaoTrocarPropriaSenha> resultado = _validadorSenha.TestValidate(requisicao);

        // Assert
        ValidationFailure erro = Assert.Single(resultado.Errors);
        Assert.Equal("newPassword", erro.PropertyName);
        if (novaSenha.Length > 0)
        {
            Assert.DoesNotContain(novaSenha, erro.ErrorMessage, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TrocarPropriaSenha_NovaDe12A128()
    {
        // Arrange
        string doze = "Aa1!" + new string('x', 8);
        string limite = "Aa1!" + new string('x', 124);
        string acima = "Aa1!" + new string('x', 125);

        // Act + Assert
        _validadorSenha.TestValidate(new RequisicaoTrocarPropriaSenha { SenhaAtual = "a", NovaSenha = doze }).ShouldNotHaveAnyValidationErrors();
        _validadorSenha.TestValidate(new RequisicaoTrocarPropriaSenha { SenhaAtual = "a", NovaSenha = limite }).ShouldNotHaveAnyValidationErrors();
        _validadorSenha.TestValidate(new RequisicaoTrocarPropriaSenha { SenhaAtual = "a", NovaSenha = acima }).ShouldHaveValidationErrorFor("newPassword");
    }

    [Theory]
    [InlineData("Ana")]
    [InlineData("  Ana Souza  ")]
    public void AtualizarMinhaConta_NomeValido_SemErros(string nome)
    {
        // Act
        TestValidationResult<RequisicaoAtualizarMinhaConta> resultado =
            _validadorConta.TestValidate(new RequisicaoAtualizarMinhaConta { NomeExibicao = nome });

        // Assert
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void AtualizarMinhaConta_NomeVazioDepoisDeAparar_ErroNoCampo(string? nome)
    {
        // Act
        TestValidationResult<RequisicaoAtualizarMinhaConta> resultado =
            _validadorConta.TestValidate(new RequisicaoAtualizarMinhaConta { NomeExibicao = nome! });

        // Assert
        Assert.Equal("displayName", Assert.Single(resultado.Errors).PropertyName);
    }

    [Fact]
    public void AtualizarMinhaConta_NomeAte120DepoisDeAparar()
    {
        // Arrange
        string limiteComEspacos = "  " + new string('n', 120) + "  ";
        string acima = new('n', 121);

        // Act + Assert
        _validadorConta.TestValidate(new RequisicaoAtualizarMinhaConta { NomeExibicao = limiteComEspacos }).ShouldNotHaveAnyValidationErrors();
        TestValidationResult<RequisicaoAtualizarMinhaConta> resultado =
            _validadorConta.TestValidate(new RequisicaoAtualizarMinhaConta { NomeExibicao = acima });
        ValidationFailure erro = Assert.Single(resultado.Errors);
        Assert.Equal("displayName", erro.PropertyName);
        Assert.DoesNotContain(acima, erro.ErrorMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("system")]
    [InlineData("light")]
    [InlineData("dark")]
    public void PreferenciaTema_ValoresDoContrato_SemErros(string tema)
    {
        // Act + Assert
        _validadorTema.TestValidate(new RequisicaoPreferenciaTema { Tema = tema }).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("Dark")]
    [InlineData("escuro")]
    [InlineData("")]
    [InlineData(null)]
    public void PreferenciaTema_ForaDaLista_ErroNoCampo(string? tema)
    {
        // Act
        TestValidationResult<RequisicaoPreferenciaTema> resultado =
            _validadorTema.TestValidate(new RequisicaoPreferenciaTema { Tema = tema! });

        // Assert
        Assert.Equal("theme", Assert.Single(resultado.Errors).PropertyName);
    }
}

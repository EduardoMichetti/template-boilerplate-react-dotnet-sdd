namespace Platform.UnitTests.Access;

using Platform.Application.Access;
using Platform.Domain.Access;
using Xunit;

/// <summary>
/// Catálogo fechado de perfis em código e vocabulário da conta publicado no contrato
/// (preferência de tema, motivo de situação e situação da senha).
/// </summary>
public sealed class TestesCodigosPerfil
{
    [Fact]
    public void Catalogo_TemAdministradorEUsuarioComNomesPtBr()
    {
        // Arrange
        Dictionary<string, string> esperado = new(StringComparer.Ordinal)
        {
            ["administrador"] = "Administrador",
            ["usuario"] = "Usuário",
        };

        // Act
        Dictionary<string, string> declarado = CodigosPerfil.Definicoes.ToDictionary(d => d.Codigo, d => d.Nome, StringComparer.Ordinal);

        // Assert
        Assert.Equal(esperado, declarado);
        Assert.Equal("administrador", CodigosPerfil.Administrador);
        Assert.Equal("usuario", CodigosPerfil.Usuario);
    }

    [Fact]
    public void Administrador_RecebeTodoOCatalogoSemLista()
    {
        // Act
        DefinicaoPerfil administrador = Assert.Single(CodigosPerfil.Definicoes, d => d.Codigo == CodigosPerfil.Administrador);

        // Assert
        Assert.True(administrador.RecebeTodoCatalogo);
        Assert.Empty(administrador.PermissoesFundacao);
    }

    [Fact]
    public void Usuario_RecebeSoConsultarOProprioContextoDaFundacao()
    {
        // Act
        DefinicaoPerfil usuario = Assert.Single(CodigosPerfil.Definicoes, d => d.Codigo == CodigosPerfil.Usuario);

        // Assert
        Assert.False(usuario.RecebeTodoCatalogo);
        Assert.Equal([CodigosPermissao.FundacaoContextoLer], usuario.PermissoesFundacao);
    }

    [Fact]
    public void Catalogo_TemCodigosUnicosNoFormato()
    {
        // Assert
        Assert.Equal(CodigosPerfil.Todos.Count, CodigosPerfil.Todos.Distinct(StringComparer.Ordinal).Count());
        Assert.All(CodigosPerfil.Todos, codigo => Assert.True(CodigosPerfil.FormatoValido(codigo), codigo));
        Assert.Equal("^[a-z][a-z0-9-]*$", CodigosPerfil.PadraoFormato);
    }

    [Theory]
    [InlineData("administrador", true)]
    [InlineData("usuario", true)]
    [InlineData("gerente-de-turno", true)]
    [InlineData("a", true)]
    [InlineData("Administrador", false)]
    [InlineData("1perfil", false)]
    [InlineData("-perfil", false)]
    [InlineData("perfil_x", false)]
    [InlineData("perfil.x", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void FormatoValido_AplicaOPadraoDeD57(string? codigo, bool valido)
    {
        // Act
        bool resultado = CodigosPerfil.FormatoValido(codigo);

        // Assert
        Assert.Equal(valido, resultado);
    }

    [Fact]
    public void FormatoValido_LimitaA64Caracteres()
    {
        // Arrange
        string codigo64 = "a" + new string('b', 63);

        // Act e Assert
        Assert.True(CodigosPerfil.FormatoValido(codigo64));
        Assert.False(CodigosPerfil.FormatoValido(codigo64 + "c"));
    }

    [Theory]
    [InlineData("administrador", true)]
    [InlineData("usuario", true)]
    [InlineData("gerente", false)]
    [InlineData("USUARIO", false)]
    [InlineData(null, false)]
    public void EhConhecido_ComparaComOCatalogoDaFundacao(string? codigo, bool conhecido)
    {
        // Act
        bool resultado = CodigosPerfil.EhConhecido(codigo);

        // Assert
        Assert.Equal(conhecido, resultado);
    }

    [Theory]
    [InlineData(PreferenciaTema.Sistema, "system")]
    [InlineData(PreferenciaTema.Claro, "light")]
    [InlineData(PreferenciaTema.Escuro, "dark")]
    public void PreferenciaTema_IdaEVoltaPeloContrato(PreferenciaTema preferencia, string contrato)
    {
        // Act
        string publicado = preferencia.ParaContrato();
        bool lido = ValoresContratoConta.TentarLerPreferenciaTema(contrato, out PreferenciaTema devolvida);

        // Assert
        Assert.Equal(contrato, publicado);
        Assert.True(lido);
        Assert.Equal(preferencia, devolvida);
    }

    [Theory]
    [InlineData(MotivoSituacaoConta.Desligamento, "dismissal")]
    [InlineData(MotivoSituacaoConta.Afastamento, "leave")]
    [InlineData(MotivoSituacaoConta.SuspeitaUsoIndevido, "suspectedMisuse")]
    [InlineData(MotivoSituacaoConta.Outro, "other")]
    public void MotivoSituacao_IdaEVoltaPeloContrato(MotivoSituacaoConta motivo, string contrato)
    {
        // Act
        string publicado = motivo.ParaContrato();
        bool lido = ValoresContratoConta.TentarLerMotivo(contrato, out MotivoSituacaoConta devolvido);

        // Assert
        Assert.Equal(contrato, publicado);
        Assert.True(lido);
        Assert.Equal(motivo, devolvido);
    }

    [Theory]
    [InlineData(SituacaoSenha.Definitiva, "definitive")]
    [InlineData(SituacaoSenha.Provisoria, "provisional")]
    [InlineData(SituacaoSenha.ProvisoriaVencida, "provisionalExpired")]
    public void SituacaoSenha_PublicadaNoContrato(SituacaoSenha situacao, string contrato)
    {
        // Act
        string publicado = situacao.ParaContrato();

        // Assert
        Assert.Equal(contrato, publicado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("System")]
    [InlineData("Sistema")]
    [InlineData("escuro")]
    public void PreferenciaTema_ValorForaDoContratoNaoELido(string? valor)
    {
        // Act
        bool lido = ValoresContratoConta.TentarLerPreferenciaTema(valor, out _);

        // Assert
        Assert.False(lido);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Desligamento")]
    [InlineData("suspected-misuse")]
    public void MotivoSituacao_ValorForaDoContratoNaoELido(string? valor)
    {
        // Act
        bool lido = ValoresContratoConta.TentarLerMotivo(valor, out _);

        // Assert
        Assert.False(lido);
    }

    [Fact]
    public void ValoresPublicados_SaoOsDoContrato()
    {
        // Assert
        Assert.Equal(["system", "light", "dark"], ValoresContratoConta.ValoresPreferenciaTema);
        Assert.Equal(["dismissal", "leave", "suspectedMisuse", "other"], ValoresContratoConta.ValoresMotivo);
    }
}

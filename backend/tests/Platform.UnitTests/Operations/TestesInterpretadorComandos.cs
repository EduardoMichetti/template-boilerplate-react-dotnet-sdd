namespace Platform.UnitTests.Operations;

using Platform.Domain.Access;
using Platform.Operations;
using Xunit;

/// <summary>
/// Testes unitários para o interpretador manual de comandos do host Platform.Operations:
/// perfil, motivo, suporte, desbloqueio, troca de perfil e comandos de permissão substituídos.
/// </summary>
public sealed class TestesInterpretadorComandos
{
    private static readonly Guid TenantValido = Guid.Parse("11111111-1111-7111-8111-111111111111");
    private static readonly Guid AmbienteValido = Guid.Parse("22222222-2222-7222-8222-222222222222");
    private static readonly Guid UsuarioValido = Guid.Parse("33333333-3333-7333-8333-333333333333");

    [Fact]
    public void ContaCriar_ComArgumentosValidos_InterpretaCorretamente()
    {
        string[] args =
        [
            "conta", "criar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--email", "operador@exemplo.test",
            "--nome-exibicao", "Operador Um",
            "--perfil", CodigosPerfil.Usuario
        ];

        RequisicaoComando comando = InterpretadorComandos.Interpretar(args);

        Assert.Equal(TipoComandoOperacao.ContaCriar, comando.Tipo);
        Assert.Equal(TenantValido, comando.IdTenant);
        Assert.Equal(AmbienteValido, comando.IdAmbiente);
        Assert.Equal("operador@exemplo.test", comando.Email);
        Assert.Equal("Operador Um", comando.NomeExibicao);
        Assert.Equal(CodigosPerfil.Usuario, comando.CodigoPerfil);
        Assert.False(comando.ContaSuporte);
        Assert.Null(comando.IdUsuario);
    }

    [Fact]
    public void ContaCriar_ComSuporte_MarcaContaSuporteSemValor()
    {
        // Arrange
        string[] args =
        [
            "conta", "criar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--email", "suporte@exemplo.test",
            "--nome-exibicao", "Suporte",
            "--suporte",
            "--perfil", CodigosPerfil.Administrador
        ];

        // Act
        RequisicaoComando comando = InterpretadorComandos.Interpretar(args);

        // Assert
        Assert.True(comando.ContaSuporte);
        Assert.Equal(CodigosPerfil.Administrador, comando.CodigoPerfil);
    }

    [Fact]
    public void ContaCriar_SemPerfil_LancaExcecao()
    {
        // Arrange
        string[] args =
        [
            "conta", "criar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--email", "operador@exemplo.test",
            "--nome-exibicao", "Operador Um"
        ];

        // Act
        var ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));

        // Assert
        Assert.Contains("--perfil", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Administrador")]
    [InlineData("1perfil")]
    [InlineData("perfil_x")]
    public void PerfilForaDoFormato_LancaExcecao(string perfil)
    {
        // Arrange
        string[] args =
        [
            "conta", "trocar-perfil",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString(),
            "--perfil", perfil
        ];

        // Act
        var ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));

        // Assert
        Assert.Contains("fora do formato", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SuporteForaDeContaCriar_LancaExcecao()
    {
        // Arrange
        string[] args =
        [
            "conta", "trocar-perfil",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString(),
            "--perfil", CodigosPerfil.Administrador,
            "--suporte"
        ];

        // Act
        var ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));

        // Assert
        Assert.Contains("--suporte", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ContaTrocarPerfil_ComArgumentosValidos_InterpretaCorretamente()
    {
        // Arrange
        string[] args =
        [
            "conta", "trocar-perfil",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString(),
            "--perfil", CodigosPerfil.Administrador
        ];

        // Act
        RequisicaoComando comando = InterpretadorComandos.Interpretar(args);

        // Assert
        Assert.Equal(TipoComandoOperacao.ContaTrocarPerfil, comando.Tipo);
        Assert.Equal(UsuarioValido, comando.IdUsuario);
        Assert.Equal(CodigosPerfil.Administrador, comando.CodigoPerfil);
    }

    [Fact]
    public void ContaDesbloquear_ComArgumentosValidos_InterpretaCorretamente()
    {
        // Arrange
        string[] args =
        [
            "conta", "desbloquear",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString()
        ];

        // Act
        RequisicaoComando comando = InterpretadorComandos.Interpretar(args);

        // Assert
        Assert.Equal(TipoComandoOperacao.ContaDesbloquear, comando.Tipo);
        Assert.Equal(UsuarioValido, comando.IdUsuario);
    }

    [Theory]
    [InlineData("desligamento", MotivoSituacaoConta.Desligamento)]
    [InlineData("afastamento", MotivoSituacaoConta.Afastamento)]
    [InlineData("suspeita-uso-indevido", MotivoSituacaoConta.SuspeitaUsoIndevido)]
    [InlineData("outro", MotivoSituacaoConta.Outro)]
    public void ContaDesativar_ComMotivo_InterpretaOMotivo(string valor, MotivoSituacaoConta esperado)
    {
        // Arrange
        string[] args =
        [
            "conta", "desativar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString(),
            "--motivo", valor
        ];

        // Act
        RequisicaoComando comando = InterpretadorComandos.Interpretar(args);

        // Assert
        Assert.Equal(esperado, comando.Motivo);
    }

    [Theory]
    [InlineData("ferias")]
    [InlineData("Desligamento")]
    [InlineData("suspeitaUsoIndevido")]
    public void ContaDesativar_ComMotivoForaDaLista_LancaMotivoDesconhecido(string valor)
    {
        // Arrange
        string[] args =
        [
            "conta", "desativar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString(),
            "--motivo", valor
        ];

        // Act
        var ex = Assert.Throws<ExcecaoComandoOperacao>(() => InterpretadorComandos.Interpretar(args));

        // Assert
        Assert.Equal(ExcecaoComandoOperacao.MotivoDesconhecido, ex.Codigo);
    }

    [Theory]
    [InlineData("conta", "reativar")]
    [InlineData("conta", "desbloquear")]
    [InlineData("conta", "redefinir-senha")]
    public void MotivoForaDeContaDesativar_LancaExcecao(string verbo, string acao)
    {
        // Arrange
        string[] args =
        [
            verbo, acao,
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString(),
            "--motivo", "outro"
        ];

        // Act
        var ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));

        // Assert
        Assert.Contains("Parâmetro não reconhecido", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ContaDesativar_ComArgumentosValidos_InterpretaCorretamente()
    {
        string[] args =
        [
            "conta", "desativar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString()
        ];

        RequisicaoComando comando = InterpretadorComandos.Interpretar(args);

        Assert.Equal(TipoComandoOperacao.ContaDesativar, comando.Tipo);
        Assert.Equal(TenantValido, comando.IdTenant);
        Assert.Equal(AmbienteValido, comando.IdAmbiente);
        Assert.Equal(UsuarioValido, comando.IdUsuario);
        Assert.Null(comando.Motivo);
    }

    [Fact]
    public void ContaReativar_ComArgumentosValidos_InterpretaCorretamente()
    {
        string[] args =
        [
            "conta", "reativar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString()
        ];

        RequisicaoComando comando = InterpretadorComandos.Interpretar(args);

        Assert.Equal(TipoComandoOperacao.ContaReativar, comando.Tipo);
        Assert.Equal(TenantValido, comando.IdTenant);
        Assert.Equal(AmbienteValido, comando.IdAmbiente);
        Assert.Equal(UsuarioValido, comando.IdUsuario);
    }

    [Fact]
    public void ContaRedefinirSenha_ComArgumentosValidos_InterpretaCorretamente()
    {
        string[] args =
        [
            "conta", "redefinir-senha",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString()
        ];

        RequisicaoComando comando = InterpretadorComandos.Interpretar(args);

        Assert.Equal(TipoComandoOperacao.ContaRedefinirSenha, comando.Tipo);
        Assert.Equal(TenantValido, comando.IdTenant);
        Assert.Equal(AmbienteValido, comando.IdAmbiente);
        Assert.Equal(UsuarioValido, comando.IdUsuario);
    }

    [Fact]
    public void ContaRevogarSessoes_ComArgumentosValidos_InterpretaCorretamente()
    {
        string[] args =
        [
            "conta", "revogar-sessoes",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString()
        ];

        RequisicaoComando comando = InterpretadorComandos.Interpretar(args);

        Assert.Equal(TipoComandoOperacao.ContaRevogarSessoes, comando.Tipo);
        Assert.Equal(TenantValido, comando.IdTenant);
        Assert.Equal(AmbienteValido, comando.IdAmbiente);
        Assert.Equal(UsuarioValido, comando.IdUsuario);
    }

    [Theory]
    [InlineData("conceder")]
    [InlineData("revogar")]
    public void ComandosDePermissao_SaoSubstituidosSemLerParametros(string acao)
    {
        // Arrange: parâmetros antigos completos, inclusive o código.
        string[] args =
        [
            "permissao", acao,
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString(),
            "--codigo", CodigosPermissao.FundacaoContextoLer
        ];

        // Act
        var ex = Assert.Throws<ExcecaoComandoOperacao>(() => InterpretadorComandos.Interpretar(args));
        var semParametros = Assert.Throws<ExcecaoComandoOperacao>(() => InterpretadorComandos.Interpretar(["permissao", acao]));

        // Assert
        Assert.Equal(ExcecaoComandoOperacao.ComandoSubstituido, ex.Codigo);
        Assert.Contains("conta trocar-perfil", ex.Message, StringComparison.Ordinal);
        Assert.Equal(ExcecaoComandoOperacao.ComandoSubstituido, semParametros.Codigo);
    }

    [Fact]
    public void SessaoLimpar_ComArgumentosValidos_InterpretaCorretamente()
    {
        string[] args =
        [
            "sessao", "limpar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString()
        ];

        RequisicaoComando comando = InterpretadorComandos.Interpretar(args);

        Assert.Equal(TipoComandoOperacao.SessaoLimpar, comando.Tipo);
        Assert.Equal(TenantValido, comando.IdTenant);
        Assert.Equal(AmbienteValido, comando.IdAmbiente);
        Assert.Null(comando.IdUsuario);
    }

    [Theory]
    [InlineData("--actor")]
    [InlineData("--senha")]
    [InlineData("--password")]
    [InlineData("--retencao-dias")]
    public void ParametrosProibidos_LancamExcecao(string parametroProibido)
    {
        string[] args =
        [
            "sessao", "limpar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            parametroProibido, "valor"
        ];

        var ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));
        Assert.Contains(parametroProibido, ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("conta", "reativar", "--senha-provisoria")]
    [InlineData("conta", "criar", "--codigo")]
    public void ParametrosQueNaoPertencemAoComando_LancamExcecao(string verbo, string acao, string parametro)
    {
        // Arrange: senha nunca vai em argumento; o código de permissão deixou de existir.
        string[] args =
        [
            verbo, acao,
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString(),
            parametro, "valor"
        ];

        // Act
        var ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));

        // Assert
        Assert.Contains("Parâmetro não reconhecido", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SuporteDuplicado_LancaExcecao()
    {
        // Arrange
        string[] args =
        [
            "conta", "criar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--email", "suporte@exemplo.test",
            "--nome-exibicao", "Suporte",
            "--perfil", CodigosPerfil.Administrador,
            "--suporte",
            "--suporte"
        ];

        // Act
        var ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));

        // Assert
        Assert.Contains("mais de uma vez", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ParametroDesconhecido_LancaExcecao()
    {
        string[] args =
        [
            "sessao", "limpar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--parametro-invalido", "teste"
        ];

        var ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));
        Assert.Contains("Parâmetro não reconhecido", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ParametroDuplicado_LancaExcecao()
    {
        string[] args =
        [
            "sessao", "limpar",
            "--id-tenant", TenantValido.ToString(),
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString()
        ];

        var ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));
        Assert.Contains("mais de uma vez", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ParametroObrigatorioAusente_LancaExcecao()
    {
        string[] args =
        [
            "conta", "desativar",
            "--id-tenant", TenantValido.ToString(),
            "--id-ambiente", AmbienteValido.ToString()
            // falta --id-usuario
        ];

        var ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));
        Assert.Contains("--id-usuario", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UuidVazio_LancaExcecao()
    {
        string[] args =
        [
            "conta", "desativar",
            "--id-tenant", Guid.Empty.ToString(),
            "--id-ambiente", AmbienteValido.ToString(),
            "--id-usuario", UsuarioValido.ToString()
        ];

        var ex = Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));
        Assert.Contains("UUID válido e não vazio", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MenosDeDoisArgumentos_LancaExcecao()
    {
        string[] args = ["conta"];
        Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));
    }

    [Fact]
    public void ComandoDesconhecido_LancaExcecao()
    {
        string[] args = ["usuario", "deletar"];
        Assert.Throws<ArgumentException>(() => InterpretadorComandos.Interpretar(args));
    }
}

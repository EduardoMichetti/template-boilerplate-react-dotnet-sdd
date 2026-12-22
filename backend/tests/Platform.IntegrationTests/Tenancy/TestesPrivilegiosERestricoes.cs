namespace Platform.IntegrationTests.Tenancy;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Platform.Domain.Auditing;
using Platform.Domain.Identifiers;
using Platform.Domain.Time;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Support;
using Platform.Tests.Common;
using Xunit;

/// <summary>
/// GRANTs mínimos emitidos pela migration, tentativas negadas e CHECKs do banco.
/// O runtime cria contas e grava o histórico (só INSERT), as concessões
/// individuais deixaram de existir e os CHECKs novos de contas e do histórico têm caso aceito e recusado.
/// </summary>
public sealed class TestesPrivilegiosERestricoes(FixtureInstalacaoPostgres fixture)
    : IClassFixture<FixtureInstalacaoPostgres>, IAsyncLifetime
{
    private readonly RelogioControlavel _relogio = new(new DateTimeOffset(2026, 11, 8, 12, 0, 0, TimeSpan.Zero).AddTicks(1234567));

    public async ValueTask InitializeAsync()
    {
        foreach (InstalacaoTestePostgres tenant in new[] { fixture.TenantA, fixture.TenantB })
        {
            await BancoTeste.MigrarAsync(tenant, _relogio, TestContext.Current.CancellationToken);
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public static TheoryData<string> ComandosNegadosAoRuntime() =>
    [
        "CREATE TABLE access.ddl_proibido (id integer)",
        "ALTER TABLE access.usuarios ADD COLUMN extra integer",
        "DELETE FROM access.sessoes_autenticacao",
        "SELECT count(*) FROM access.operacoes_acesso",
        "UPDATE access.operacoes_acesso SET \"CodigoResultado\" = 'X'",
        "DELETE FROM access.operacoes_acesso",
        "INSERT INTO access.reivindicacoes_usuario (\"FkIdUsuario\", \"ClaimType\") VALUES (gen_random_uuid(), 'x')",
        "INSERT INTO access.logins_usuario (\"LoginProvider\", \"ProviderKey\", \"FkIdUsuario\") VALUES ('p', 'k', gen_random_uuid())",
        "INSERT INTO access.tokens_usuario (\"FkIdUsuario\", \"LoginProvider\", \"Name\") VALUES (gen_random_uuid(), 'p', 'n')",
        "UPDATE foundation.identidade_banco SET \"EpocaAcesso\" = gen_random_uuid()",
        "DELETE FROM access.usuarios",
    ];

    public static TheoryData<string> ComandosNegadosAoOperador() =>
    [
        "CREATE TABLE access.ddl_proibido (id integer)",
        "UPDATE access.operacoes_acesso SET \"CodigoResultado\" = 'X'",
        "DELETE FROM access.operacoes_acesso",
        "UPDATE foundation.identidade_banco SET \"EpocaAcesso\" = gen_random_uuid()",
        "DELETE FROM foundation.identidade_banco",
        "INSERT INTO access.reivindicacoes_usuario (\"FkIdUsuario\", \"ClaimType\") VALUES (gen_random_uuid(), 'x')",
        "DELETE FROM access.usuarios",
    ];

    [Theory]
    [MemberData(nameof(ComandosNegadosAoRuntime))]
    public async Task Runtime_NaoTemPrivilegioAlemDoNecessario(string sql)
    {
        PostgresException negado = await Assert.ThrowsAsync<PostgresException>(() => ExecutarAsync(fixture.TenantA.StringConexaoExecucao, sql));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, negado.SqlState);
    }

    [Theory]
    [MemberData(nameof(ComandosNegadosAoOperador))]
    public async Task Operador_NaoAlteraHistoricoMarcadorNemTabelasAuxiliares(string sql)
    {
        PostgresException negado = await Assert.ThrowsAsync<PostgresException>(() => ExecutarAsync(fixture.TenantA.StringConexaoOperadorUm, sql));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, negado.SqlState);
    }

    [Fact]
    public async Task Runtime_NaoConectaEmOutraInstalacao()
    {
        NpgsqlConnectionStringBuilder cruzada = new(fixture.TenantA.StringConexaoExecucao) { Database = fixture.TenantB.NomeBancoDados };
        await using NpgsqlConnection conexao = new(cruzada.ConnectionString);

        PostgresException negado = await Assert.ThrowsAsync<PostgresException>(() => conexao.OpenAsync(TestContext.Current.CancellationToken));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, negado.SqlState);
    }

    [Theory]
    [InlineData(29)]
    [InlineData(721)]
    public async Task CheckDeTeto_RejeitaSessaoForaDe30a720Minutos(int tetoMinutos)
    {
        Guid idUsuario = await CriarContaAsync(fixture.TenantA);

        PostgresException violacao = await Assert.ThrowsAsync<PostgresException>(
            () => InserirSessaoSqlAsync(idUsuario, tetoMinutos, janelaMinutos: 5, TimeSpan.Zero, revogadaComTicket: false));

        Assert.Equal(PostgresErrorCodes.CheckViolation, violacao.SqlState);
        Assert.Equal("ck_sessoes_autenticacao_teto", violacao.ConstraintName);
    }

    [Theory]
    [InlineData(600, 4)]
    [InlineData(600, 241)]
    [InlineData(30, 31)]
    [InlineData(60, 61)]
    public async Task CheckDeJanela_RejeitaForaDe5a240OuMaiorQueTeto(int tetoMinutos, int janelaMinutos)
    {
        Guid idUsuario = await CriarContaAsync(fixture.TenantA);

        PostgresException violacao = await Assert.ThrowsAsync<PostgresException>(
            () => InserirSessaoSqlAsync(idUsuario, tetoMinutos, janelaMinutos, TimeSpan.Zero, revogadaComTicket: false));

        Assert.Equal(PostgresErrorCodes.CheckViolation, violacao.SqlState);
        Assert.Equal("ck_sessoes_autenticacao_janela_inatividade", violacao.ConstraintName);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(600 * 60 * 1_000_000L)]
    [InlineData(601 * 60 * 1_000_000L)]
    public async Task CheckDeUltimoUso_RejeitaForaDeCriacaoAteTeto(long microssegundosDesdeCriacao)
    {
        Guid idUsuario = await CriarContaAsync(fixture.TenantA);
        TimeSpan deslocamento = TimeSpan.FromMicroseconds(microssegundosDesdeCriacao);

        PostgresException violacao = await Assert.ThrowsAsync<PostgresException>(
            () => InserirSessaoSqlAsync(idUsuario, 600, 30, deslocamento, revogadaComTicket: false));

        Assert.Equal(PostgresErrorCodes.CheckViolation, violacao.SqlState);
        Assert.Equal("ck_sessoes_autenticacao_ultimo_uso", violacao.ConstraintName);
    }

    [Theory]
    [InlineData(30, 5)]
    [InlineData(720, 240)]
    [InlineData(30, 30)]
    [InlineData(600, 30)]
    public async Task ChecksDeSessao_AceitamLimites(int tetoMinutos, int janelaMinutos)
    {
        Guid idUsuario = await CriarContaAsync(fixture.TenantA);

        await InserirSessaoSqlAsync(idUsuario, tetoMinutos, janelaMinutos, TimeSpan.Zero, revogadaComTicket: false);
        await InserirSessaoSqlAsync(idUsuario, tetoMinutos, janelaMinutos, TimeSpan.FromMinutes(tetoMinutos) - TimeSpan.FromMicroseconds(1), revogadaComTicket: false);
    }

    [Fact]
    public async Task CheckDeSessaoRevogada_RejeitaTicketRemanescente()
    {
        Guid idUsuario = await CriarContaAsync(fixture.TenantA);

        PostgresException violacao = await Assert.ThrowsAsync<PostgresException>(
            () => InserirSessaoSqlAsync(idUsuario, 600, 30, TimeSpan.Zero, revogadaComTicket: true));

        Assert.Equal("ck_sessoes_autenticacao_revogada_sem_ticket", violacao.ConstraintName);
    }

    [Fact]
    public async Task CheckDeLimpeza_RejeitaCamposForaDeLimparSessoes()
    {
        string sql = "INSERT INTO access.operacoes_acesso (\"IdOperacao\", \"IdTenant\", \"IdAmbiente\", \"LoginOperador\", \"TipoOperacao\", " +
            "\"RegistradaEm\", \"Resultado\", \"CodigoResultado\", \"RetencaoDias\", \"InstanteCorte\", \"QuantidadeRemovida\", \"PapelExecutor\") " +
            "VALUES (gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), 'op', 'CriarConta', now(), 'Sucesso', 'SUCESSO', 30, now(), 0, 'Operador')";

        PostgresException violacao = await Assert.ThrowsAsync<PostgresException>(() => ExecutarAsync(fixture.TenantA.StringConexaoOperadorUm, sql));
        Assert.Equal("ck_operacoes_acesso_limpeza", violacao.ConstraintName);
    }

    [Fact]
    public async Task Runtime_TemExatamenteOsPrivilegiosDaL5()
    {
        // Arrange
        string[] esperado =
        [
            "access.operacoes_acesso:INSERT",
            "access.sessoes_autenticacao:INSERT",
            "access.sessoes_autenticacao:SELECT",
            "access.sessoes_autenticacao:UPDATE",
            "access.usuarios:INSERT",
            "access.usuarios:SELECT",
            "access.usuarios:UPDATE",
            "foundation.__EFMigrationsHistory:SELECT",
            "foundation.identidade_banco:SELECT",
            "schema.access:USAGE",
            "schema.foundation:USAGE",
        ];

        // Act
        IReadOnlyList<string> privilegios = await InspecaoBancoTeste.LerPrivilegiosAsync(fixture.TenantA, fixture.TenantA.PapelExecucao);

        // Assert
        Assert.Equal(InspecaoBancoTeste.Ordenar(esperado), privilegios);
    }

    [Fact]
    public async Task NenhumaIdentidade_AlteraOuApagaOHistorico()
    {
        // Arrange
        InstalacaoTestePostgres a = fixture.TenantA;
        string[] papeis = [a.PapelExecucao, a.PapelOperador, a.PapelAgendador];

        // Act
        List<string> privilegios = [];
        foreach (string papel in papeis)
        {
            privilegios.AddRange((await InspecaoBancoTeste.LerPrivilegiosAsync(a, papel)).Select(p => $"{papel}={p}"));
        }

        // Assert
        Assert.DoesNotContain(privilegios, p => p.EndsWith("access.operacoes_acesso:UPDATE", StringComparison.Ordinal));
        Assert.DoesNotContain(privilegios, p => p.EndsWith("access.operacoes_acesso:DELETE", StringComparison.Ordinal));
        Assert.DoesNotContain(privilegios, p => p.Contains("permissoes_usuario", StringComparison.Ordinal));
    }

    public static TheoryData<string, string> ContasRecusadas() => new()
    {
        { "ck_usuarios_codigo_perfil", "\"CodigoPerfil\" = 'Administrador'" },
        { "ck_usuarios_codigo_perfil", "\"CodigoPerfil\" = '1perfil'" },
        { "ck_usuarios_preferencia_tema", "\"PreferenciaTema\" = 'Dark'" },
        { "ck_usuarios_desativacao", "\"EstaAtivo\" = false" },
        { "ck_usuarios_desativacao", "\"DesativadaEm\" = now()" },
        { "ck_usuarios_desativacao", "\"MotivoDesativacao\" = 'Outro'" },
        { "ck_usuarios_bloqueio", "\"MotivoBloqueio\" = 'Outro'" },
        { "ck_usuarios_suporte_administrador", "\"ContaSuporte\" = true" },
        { "ck_usuarios_motivo_bloqueio", "\"BloqueadaEm\" = now(), \"MotivoBloqueio\" = 'Ferias'" },
        { "ck_usuarios_motivo_desativacao", "\"EstaAtivo\" = false, \"DesativadaEm\" = now(), \"MotivoDesativacao\" = 'Ferias'" },
    };

    [Theory]
    [MemberData(nameof(ContasRecusadas))]
    public async Task ChecksDeConta_RecusamEstadoIncoerente(string constraint, string atribuicao)
    {
        // Arrange
        Guid idUsuario = await CriarContaAsync(fixture.TenantA);

        // Act
        PostgresException violacao = await Assert.ThrowsAsync<PostgresException>(
            () => ExecutarAsync(fixture.TenantA.StringConexaoProprietario, $"UPDATE access.usuarios SET {atribuicao} WHERE \"IdUsuario\" = '{idUsuario}'"));

        // Assert
        Assert.Equal(PostgresErrorCodes.CheckViolation, violacao.SqlState);
        Assert.Equal(constraint, violacao.ConstraintName);
    }

    [Theory]
    [InlineData("\"CodigoPerfil\" = 'gerente-de-turno'")]
    [InlineData("\"PreferenciaTema\" = 'Escuro'")]
    [InlineData("\"EstaAtivo\" = false, \"DesativadaEm\" = now(), \"MotivoDesativacao\" = 'Desligamento'")]
    [InlineData("\"EstaAtivo\" = false, \"DesativadaEm\" = now()")]
    [InlineData("\"BloqueadaEm\" = now(), \"MotivoBloqueio\" = 'SuspeitaUsoIndevido'")]
    [InlineData("\"BloqueadaEm\" = now()")]
    [InlineData("\"CodigoPerfil\" = 'administrador', \"ContaSuporte\" = true")]
    [InlineData("\"SenhaProvisoriaAte\" = now(), \"UltimoAcessoEm\" = now(), \"PrimeiroAcessoConcluido\" = false")]
    public async Task ChecksDeConta_AceitamEstadoCoerente(string atribuicao)
    {
        // Arrange
        Guid idUsuario = await CriarContaAsync(fixture.TenantA);

        // Act
        await ExecutarAsync(fixture.TenantA.StringConexaoProprietario, $"UPDATE access.usuarios SET {atribuicao} WHERE \"IdUsuario\" = '{idUsuario}'");

        // Assert
        Assert.Equal(1L, await InspecaoBancoTeste.EscalarAdminAsync<long>(
            fixture.TenantA, $"SELECT count(*) FROM access.usuarios WHERE \"IdUsuario\" = '{idUsuario}'"));
    }

    public static TheoryData<string, string> RegistrosRecusados() => new()
    {
        { "ck_operacoes_acesso_papel_executor", "'Usuario', 'TrocarPropriaSenha', 'op', @autor" },
        { "ck_operacoes_acesso_papel_executor", "'Usuario', 'TrocarPropriaSenha', NULL, NULL" },
        { "ck_operacoes_acesso_papel_executor", "'Usuario', 'RevisarAcesso', NULL, @autor" },
        { "ck_operacoes_acesso_papel_executor", "'Usuario', 'ConcederPermissao', NULL, @autor" },
        { "ck_operacoes_acesso_papel_executor", "'Usuario', 'RevogarTodasSessoes', NULL, @autor" },
        { "ck_operacoes_acesso_papel_executor", "'Operador', 'CriarConta', 'op', @autor" },
        { "ck_operacoes_acesso_papel_executor", "'Operador', 'CriarConta', NULL, NULL" },
        { "ck_operacoes_acesso_tipo_operacao", "'Operador', 'Inventado', 'op', NULL" },
    };

    [Theory]
    [MemberData(nameof(RegistrosRecusados))]
    public async Task ChecksDoHistorico_RecusamAutoriaIncoerente(string constraint, string papelTipoLoginAutor)
    {
        // Act
        PostgresException violacao = await Assert.ThrowsAsync<PostgresException>(
            () => InserirRegistroAsync(papelTipoLoginAutor, extras: string.Empty, valoresExtras: string.Empty));

        // Assert
        Assert.Equal(PostgresErrorCodes.CheckViolation, violacao.SqlState);
        Assert.Equal(constraint, violacao.ConstraintName);
    }

    public static TheoryData<string, string, string, string> RegistrosDeColunasRecusados() => new()
    {
        { "ck_operacoes_acesso_perfil", "'Usuario', 'DesbloquearConta', NULL, @autor", "\"CodigoPerfilNovo\"", "'usuario'" },
        { "ck_operacoes_acesso_perfil", "'Usuario', 'TrocarPerfil', NULL, @autor", "\"CodigoPerfilNovo\"", "'usuario'" },
        { "ck_operacoes_acesso_perfil", "'Operador', 'CriarConta', 'op', NULL", "\"CodigoPerfilAnterior\", \"CodigoPerfilNovo\"", "'usuario', 'administrador'" },
        { "ck_operacoes_acesso_motivo", "'Usuario', 'TrocarPropriaSenha', NULL, @autor", "\"MotivoSituacao\"", "'Outro'" },
        { "ck_operacoes_acesso_motivo", "'Usuario', 'BloquearConta', NULL, @autor", "\"NomeAnterior\", \"NomeNovo\", \"EmailAnterior\", \"EmailNovo\"", "NULL, NULL, NULL, NULL" },
        { "ck_operacoes_acesso_motivo", "'Usuario', 'DesativarConta', NULL, @autor", "\"MotivoSituacao\"", "'Ferias'" },
        { "ck_operacoes_acesso_correcao", "'Usuario', 'TrocarPropriaSenha', NULL, @autor", "\"NomeAnterior\", \"NomeNovo\"", "'A', 'B'" },
        { "ck_operacoes_acesso_correcao", "'Usuario', 'CorrigirProprioNome', NULL, @autor", "\"EmailAnterior\", \"EmailNovo\"", "'a@exemplo.test', 'b@exemplo.test'" },
        { "ck_operacoes_acesso_correcao", "'Usuario', 'CorrigirDadosConta', NULL, @autor", "\"NomeNovo\"", "'B'" },
        { "ck_operacoes_acesso_correcao", "'Usuario', 'CorrigirDadosConta', NULL, @autor", "\"NomeAnterior\", \"NomeNovo\"", "NULL, NULL" },
        { "ck_operacoes_acesso_correcao", "'Usuario', 'CorrigirProprioNome', NULL, @autor", "\"NomeAnterior\", \"NomeNovo\"", "NULL, NULL" },
    };

    [Theory]
    [MemberData(nameof(RegistrosDeColunasRecusados))]
    public async Task ChecksDoHistorico_RecusamColunaForaDoTipo(string constraint, string papelTipoLoginAutor, string colunas, string valores)
    {
        // Act
        PostgresException violacao = await Assert.ThrowsAsync<PostgresException>(
            () => InserirRegistroAsync(papelTipoLoginAutor, $", {colunas}", $", {valores}"));

        // Assert
        Assert.Equal(PostgresErrorCodes.CheckViolation, violacao.SqlState);
        Assert.Equal(constraint, violacao.ConstraintName);
    }

    public static TheoryData<string, string, string> RegistrosAceitos() => new()
    {
        { "'Usuario', 'TrocarPropriaSenha', NULL, @autor", string.Empty, string.Empty },
        { "'Usuario', 'TrocarPerfil', NULL, @autor", ", \"CodigoPerfilAnterior\", \"CodigoPerfilNovo\"", ", 'usuario', 'administrador'" },
        { "'Operador', 'CriarConta', 'op', NULL", ", \"CodigoPerfilNovo\"", ", 'administrador'" },
        { "'Operador', 'CriarConta', 'op', NULL", string.Empty, string.Empty },
        { "'Usuario', 'BloquearConta', NULL, @autor", ", \"MotivoSituacao\"", ", 'Afastamento'" },
        { "'Operador', 'DesativarConta', 'op', NULL", string.Empty, string.Empty },
        { "'Operador', 'DesativarConta', 'op', NULL", ", \"MotivoSituacao\"", ", 'Desligamento'" },
        { "'Usuario', 'CorrigirProprioNome', NULL, @autor", ", \"NomeAnterior\", \"NomeNovo\"", ", 'A', 'B'" },
        { "'Usuario', 'CorrigirDadosConta', NULL, @autor", ", \"EmailAnterior\", \"EmailNovo\"", ", 'a@exemplo.test', 'b@exemplo.test'" },
        { "'Operador', 'DesbloquearConta', 'op', NULL", string.Empty, string.Empty },
        { "'Operador', 'ConcederPermissao', 'op', NULL", string.Empty, string.Empty },
    };

    [Theory]
    [MemberData(nameof(RegistrosAceitos))]
    public async Task ChecksDoHistorico_AceitamRegistroCoerentePeloRuntime(string papelTipoLoginAutor, string colunas, string valores)
    {
        // Act
        Guid idOperacao = await InserirRegistroAsync(papelTipoLoginAutor, colunas, valores);

        // Assert
        Assert.Equal(1L, await InspecaoBancoTeste.EscalarAdminAsync<long>(
            fixture.TenantA, $"SELECT count(*) FROM access.operacoes_acesso WHERE \"IdOperacao\" = '{idOperacao}'"));
    }

    [Fact]
    public async Task Instantes_GravadosELidosComOffsetZeroEMicrossegundosIguais()
    {
        Guid idUsuario = await CriarContaAsync(fixture.TenantA);
        ContextoOperacaoTeste contexto = ContextoOperacaoTeste.Criar(_relogio, TipoAutor.Usuario, idUsuario.ToString());
        SessaoAutenticacao sessao = new()
        {
            IdSessao = IdentificadorV7.Gerar(contexto.InstanteOperacao),
            FkIdUsuario = idUsuario,
            EpocaAcesso = IdentificadorV7.Gerar(contexto.InstanteOperacao),
            TicketProtegido = [1, 2, 3],
            TetoAbsolutoEm = contexto.InstanteOperacao.AddMinutes(600),
            JanelaInatividadeMinutos = 30,
            UltimoUsoEm = contexto.InstanteOperacao,
        };

        await using (AcessoTenantDbContext gravacao = BancoTeste.CriarContexto(fixture.TenantA.StringConexaoExecucao, contexto))
        {
            gravacao.Sessoes.Add(sessao);
            await gravacao.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using AcessoTenantDbContext leitura = BancoTeste.CriarContexto(fixture.TenantA.StringConexaoExecucao);
        SessaoAutenticacao lida = await leitura.Sessoes.AsNoTracking().SingleAsync(s => s.IdSessao == sessao.IdSessao, TestContext.Current.CancellationToken);

        Assert.Equal(TimeSpan.Zero, lida.CriadoEm.Offset);
        Assert.Equal(contexto.InstanteOperacao, lida.CriadoEm);
        Assert.Equal(contexto.InstanteOperacao.UtcTicks, lida.CriadoEm.UtcTicks);
        Assert.Equal(sessao.TetoAbsolutoEm, lida.TetoAbsolutoEm);
        Assert.Equal(contexto.InstanteOperacao, lida.UltimoUsoEm);
        Assert.Equal(TimeSpan.Zero, lida.UltimoUsoEm.Offset);
        Assert.Equal(0, lida.CriadoEm.Ticks % 10);
    }

    [Fact]
    public async Task TabelasAuxiliaresDoIdentityPermanecemVazias()
    {
        await CriarContaAsync(fixture.TenantA);
        await using NpgsqlConnection conexao = new(fixture.TenantA.StringConexaoProprietario);
        await conexao.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlCommand comando = new(
            "SELECT (SELECT count(*) FROM access.reivindicacoes_usuario) + (SELECT count(*) FROM access.logins_usuario) + (SELECT count(*) FROM access.tokens_usuario)",
            conexao);

        Assert.Equal(0L, await comando.ExecuteScalarAsync(TestContext.Current.CancellationToken));
    }

    private static async Task ExecutarAsync(string conexaoTexto, string sql)
    {
        await using NpgsqlConnection conexao = new(conexaoTexto);
        await conexao.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlCommand comando = new(sql, conexao);
        await comando.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private async Task<Guid> CriarContaAsync(InstalacaoTestePostgres tenant)
    {
        ContextoOperacaoTeste contexto = ContextoOperacaoTeste.Criar(_relogio, TipoAutor.Operador, tenant.LoginOperadorUm);
        await using EscopoIdentityTeste escopo = EscopoIdentityTeste.Criar(tenant.StringConexaoOperadorUm, contexto);
        string email = $"conta_{Guid.CreateVersion7(contexto.InstanteOperacao):N}@tenant.local";
        UsuarioAplicacao conta = new()
        {
            Id = IdentificadorV7.Gerar(contexto.InstanteOperacao),
            FkIdTenant = tenant.IdTenant,
            UserName = email,
            Email = email,
            NomeExibicao = "Conta de privilégios",
            LockoutEnabled = true,
        };
        IdentityResult resultado = await escopo.GerenciadorUsuarios.CreateAsync(conta, "SenhaSegura123!");
        Assert.True(resultado.Succeeded);
        return conta.Id;
    }

    /// <summary>
    /// Insere um registro do histórico pelo runtime (INSERT concedido). <paramref name="papelTipoLoginAutor"/>
    /// traz, nesta ordem, <c>PapelExecutor</c>, <c>TipoOperacao</c>, <c>LoginOperador</c> e <c>IdUsuarioAutor</c>.
    /// </summary>
    private async Task<Guid> InserirRegistroAsync(string papelTipoLoginAutor, string extras, string valoresExtras)
    {
        Guid idOperacao = Guid.CreateVersion7();
        string sql = "INSERT INTO access.operacoes_acesso (\"IdOperacao\", \"IdTenant\", \"IdAmbiente\", \"IdUsuarioAlvo\", " +
            "\"PapelExecutor\", \"TipoOperacao\", \"LoginOperador\", \"IdUsuarioAutor\", \"RegistradaEm\", \"Resultado\", \"CodigoResultado\"" + extras + ") " +
            $"VALUES (@id, @tenant, @ambiente, @alvo, {papelTipoLoginAutor}, now(), 'Sucesso', 'SUCESSO'{valoresExtras})";
        await using NpgsqlConnection conexao = new(fixture.TenantA.StringConexaoExecucao);
        await conexao.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("id", idOperacao);
        comando.Parameters.AddWithValue("tenant", fixture.TenantA.IdTenant);
        comando.Parameters.AddWithValue("ambiente", fixture.TenantA.IdAmbiente);
        comando.Parameters.AddWithValue("alvo", Guid.CreateVersion7());
        comando.Parameters.AddWithValue("autor", Guid.CreateVersion7());
        await comando.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        return idOperacao;
    }

    private async Task InserirSessaoSqlAsync(Guid idUsuario, int tetoMinutos, int janelaMinutos, TimeSpan ultimoUsoDesdeCriacao, bool revogadaComTicket)
    {
        string revogada = revogadaComTicket ? "@criado" : "NULL";
        string sql = "INSERT INTO access.sessoes_autenticacao (\"IdSessao\", \"FkIdUsuario\", \"EpocaAcesso\", \"TicketProtegido\", \"TetoAbsolutoEm\", " +
            "\"JanelaInatividadeMinutos\", \"UltimoUsoEm\", \"RevogadaEm\", \"Versao\", \"CriadoEm\", \"TipoAutorCriacao\", \"AutorCriacao\", \"IdOperacaoCriacao\") " +
            $"VALUES (gen_random_uuid(), '{idUsuario}', gen_random_uuid(), '\\x01'::bytea, @criado + @teto, @janela, @criado + @ultimoUso, {revogada}, 1, @criado, 'Usuario', 'u', gen_random_uuid())";
        await using NpgsqlConnection conexao = new(fixture.TenantA.StringConexaoExecucao);
        await conexao.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("criado", InstanteUtc.Normalizar(_relogio.GetUtcNow()));
        comando.Parameters.AddWithValue("teto", TimeSpan.FromMinutes(tetoMinutos));
        comando.Parameters.AddWithValue("janela", janelaMinutos);
        comando.Parameters.AddWithValue("ultimoUso", ultimoUsoDesdeCriacao);
        await comando.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}

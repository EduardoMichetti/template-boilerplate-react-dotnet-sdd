namespace Platform.IntegrationTests.Tenancy;

using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Platform.Application.Tenancy;
using Platform.Infrastructure.Persistence.DesignTime;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Support;
using Xunit;

/// <summary>
/// Migration incremental <c>PerfisAdministracaoContas</c>, no padrão da
/// Banco novo com a cadeia completa, atualização de um banco da v2 com dados sintéticos migrando só
/// A (B intacto), privilégios exatamente os previstos e a readiness recusando banco sem a migration.
/// Cada cenário usa bancos próprios da fixture.
/// </summary>
public sealed partial class TestesMigracaoPerfisAdministracaoContas(FixtureInstalacaoPostgres fixture)
    : IClassFixture<FixtureInstalacaoPostgres>
{
    private const string SufixoV2 = "_PermissoesAgendadorSessoes";
    private const string SufixoL5 = "_PerfisAdministracaoContas";
    private const string TabelaConcessoes = "access.permissoes_usuario";

    /// <summary>Privilégios do runtime depois da migration: +INSERT em contas e no histórico.</summary>
    private static readonly string[] PrivilegiosRuntime =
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

    /// <summary>Privilégios do grupo de operadores depois da migration: nada sobre a tabela removida.</summary>
    private static readonly string[] PrivilegiosOperador =
    [
        "access.operacoes_acesso:INSERT",
        "access.sessoes_autenticacao:DELETE",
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

    /// <summary>Privilégios do grupo do agendador: inalterados desde a v2.</summary>
    private static readonly string[] PrivilegiosAgendador =
    [
        "access.operacoes_acesso:INSERT",
        "access.sessoes_autenticacao:DELETE",
        "access.sessoes_autenticacao:SELECT",
        "foundation.__EFMigrationsHistory:SELECT",
        "foundation.identidade_banco:SELECT",
        "schema.access:USAGE",
        "schema.foundation:USAGE",
    ];

    private static readonly string[] TiposOperacaoV2 =
    [
        "CriarConta", "DesativarConta", "ReativarConta", "RedefinirSenha", "RevogarSessoes",
        "ConcederPermissao", "RevogarPermissao", "LimparSessoes", "RevogarTodasSessoes", "RevisarAcesso",
    ];

    private static readonly DateTimeOffset Agora = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void Cadeia_TemAInicialAV2EAL5NestaOrdem()
    {
        // Act
        (_, string v2, string l5) = Cadeia();

        // Assert
        Assert.EndsWith(SufixoV2, v2, StringComparison.Ordinal);
        Assert.EndsWith(SufixoL5, l5, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BancoNovo_AplicaACadeiaCompletaEReaplicaSemEfeito()
    {
        // Arrange
        (string inicial, string v2, string l5) = Cadeia();
        InstalacaoTestePostgres nova = await fixture.CriarInstalacaoAsync("pnov", comAgendador: true, Token);

        // Act
        await BancoTeste.MigrarAsync(nova, tokenCancelamento: Token);
        IReadOnlyList<string> runtime = await InspecaoBancoTeste.LerPrivilegiosAsync(nova, nova.PapelExecucao);
        await BancoTeste.MigrarAsync(nova, tokenCancelamento: Token);

        // Assert
        Assert.Equal([inicial, v2, l5], await InspecaoBancoTeste.LerHistoricoAsync(nova));
        Assert.False(await ExisteTabelaAsync(nova, TabelaConcessoes));
        Assert.Equal(InspecaoBancoTeste.Ordenar(PrivilegiosRuntime), runtime);
        Assert.Equal(InspecaoBancoTeste.Ordenar(PrivilegiosRuntime), await InspecaoBancoTeste.LerPrivilegiosAsync(nova, nova.PapelExecucao));
        Assert.Equal(InspecaoBancoTeste.Ordenar(PrivilegiosOperador), await InspecaoBancoTeste.LerPrivilegiosAsync(nova, nova.PapelOperador));
        Assert.Equal(InspecaoBancoTeste.Ordenar(PrivilegiosAgendador), await InspecaoBancoTeste.LerPrivilegiosAsync(nova, nova.PapelAgendador));
    }

    [Fact]
    public async Task AtualizacaoDaV2_PreservaDadosDeixaTodasAsContasComoUsuarioEBIntacto()
    {
        // Arrange
        (string inicial, string v2, string l5) = Cadeia();
        InstalacaoTestePostgres a = await fixture.CriarInstalacaoAsync("pupa", comAgendador: true, Token);
        InstalacaoTestePostgres b = await fixture.CriarInstalacaoAsync("pupb", comAgendador: true, Token);
        Dictionary<string, Guid> contasA = [];
        foreach (InstalacaoTestePostgres publicada in new[] { a, b })
        {
            await BancoTeste.MigrarAteAsync(publicada, v2, tokenCancelamento: Token);
            Dictionary<string, Guid> contas = await SemearDadosV2Async(publicada);
            if (publicada == a)
            {
                contasA = contas;
            }
        }

        Dictionary<string, IReadOnlyList<string>> colunasA = await InspecaoBancoTeste.LerColunasAsync(a);
        Dictionary<string, IReadOnlyList<string>> colunasB = await InspecaoBancoTeste.LerColunasAsync(b);
        colunasA.Remove(TabelaConcessoes);
        Dictionary<string, string> impressaoA = await InspecaoBancoTeste.ImprimirAsync(a, colunasA);
        Dictionary<string, string> impressaoB = await InspecaoBancoTeste.ImprimirAsync(b, colunasB);
        IReadOnlyList<string> agendadorB = await InspecaoBancoTeste.LerPrivilegiosAsync(b, b.PapelAgendador);
        IReadOnlyList<string> runtimeB = await InspecaoBancoTeste.LerPrivilegiosAsync(b, b.PapelExecucao);

        // Act
        await BancoTeste.MigrarAsync(a, tokenCancelamento: Token);

        // Assert: A atualizado, dados da v2 preservados, concessões removidas.
        Assert.Equal([inicial, v2, l5], await InspecaoBancoTeste.LerHistoricoAsync(a));
        Assert.Equal(impressaoA, await InspecaoBancoTeste.ImprimirAsync(a, colunasA));
        Assert.False(await ExisteTabelaAsync(a, TabelaConcessoes));
        Assert.Equal(
            ["usuario|Sistema|False|True||||||"],
            (await LerEstadoContasAsync(a)).Distinct());
        Assert.Equal(
            await LerAsync(a, "SELECT coalesce(\"AlteradoEm\", \"CriadoEm\")::text FROM access.usuarios WHERE \"IdUsuario\" = @id", contasA["desativadaAlterada"]),
            await LerAsync(a, "SELECT \"DesativadaEm\"::text FROM access.usuarios WHERE \"IdUsuario\" = @id", contasA["desativadaAlterada"]));
        Assert.Equal(
            await LerAsync(a, "SELECT \"CriadoEm\"::text FROM access.usuarios WHERE \"IdUsuario\" = @id", contasA["desativadaSemAlteracao"]),
            await LerAsync(a, "SELECT \"DesativadaEm\"::text FROM access.usuarios WHERE \"IdUsuario\" = @id", contasA["desativadaSemAlteracao"]));
        Assert.Null(await LerAsync(a, "SELECT \"DesativadaEm\"::text FROM access.usuarios WHERE \"IdUsuario\" = @id", contasA["ativa"]));
        Assert.Equal(InspecaoBancoTeste.Ordenar(PrivilegiosRuntime), await InspecaoBancoTeste.LerPrivilegiosAsync(a, a.PapelExecucao));
        Assert.Equal(InspecaoBancoTeste.Ordenar(PrivilegiosOperador), await InspecaoBancoTeste.LerPrivilegiosAsync(a, a.PapelOperador));
        Assert.Equal(InspecaoBancoTeste.Ordenar(PrivilegiosAgendador), await InspecaoBancoTeste.LerPrivilegiosAsync(a, a.PapelAgendador));

        // Assert: B não foi tocado.
        Assert.Equal([inicial, v2], await InspecaoBancoTeste.LerHistoricoAsync(b));
        Assert.Equal(impressaoB, await InspecaoBancoTeste.ImprimirAsync(b, colunasB));
        Assert.True(await ExisteTabelaAsync(b, TabelaConcessoes));
        Assert.Equal(agendadorB, await InspecaoBancoTeste.LerPrivilegiosAsync(b, b.PapelAgendador));
        Assert.Equal(runtimeB, await InspecaoBancoTeste.LerPrivilegiosAsync(b, b.PapelExecucao));
    }

    [Fact]
    public async Task AtualizacaoDaV2_RegistrosAntigosContinuamValidosNosChecksNovos()
    {
        // Arrange
        (_, string v2, _) = Cadeia();
        InstalacaoTestePostgres a = await fixture.CriarInstalacaoAsync("preg", comAgendador: true, Token);
        await BancoTeste.MigrarAteAsync(a, v2, tokenCancelamento: Token);
        await SemearDadosV2Async(a);
        long registrosAntes = await InspecaoBancoTeste.EscalarAdminAsync<long>(a, "SELECT count(*) FROM access.operacoes_acesso");

        // Act
        await BancoTeste.MigrarAsync(a, tokenCancelamento: Token);

        // Assert: os CHECKs novos foram criados validando as linhas existentes (sem NOT VALID).
        Assert.Equal(registrosAntes, await InspecaoBancoTeste.EscalarAdminAsync<long>(a, "SELECT count(*) FROM access.operacoes_acesso"));
        Assert.Equal(0L, await InspecaoBancoTeste.EscalarAdminAsync<long>(
            a,
            "SELECT count(*) FROM pg_constraint c JOIN pg_class t ON t.oid = c.conrelid " +
            "WHERE t.relname IN ('usuarios', 'operacoes_acesso') AND c.contype = 'c' AND NOT c.convalidated"));
        Assert.Equal(
            ["ck_operacoes_acesso_correcao", "ck_operacoes_acesso_motivo", "ck_operacoes_acesso_papel_executor", "ck_operacoes_acesso_perfil", "ck_operacoes_acesso_tipo_operacao"],
            await LerNomesChecksAsync(a, "operacoes_acesso", ["correcao", "motivo", "papel_executor", "perfil", "tipo_operacao"]));
        Assert.Equal(
            ["ck_usuarios_bloqueio", "ck_usuarios_codigo_perfil", "ck_usuarios_desativacao", "ck_usuarios_motivo_bloqueio", "ck_usuarios_motivo_desativacao", "ck_usuarios_preferencia_tema", "ck_usuarios_suporte_administrador"],
            await LerNomesChecksAsync(a, "usuarios", ["bloqueio", "codigo_perfil", "desativacao", "motivo_bloqueio", "motivo_desativacao", "preferencia_tema", "suporte_administrador"]));
    }

    [Fact]
    public async Task VersaoAtual_RecusaNaReadinessBancoSemAMigrationDaL5()
    {
        // Arrange
        (_, string v2, _) = Cadeia();
        InstalacaoTestePostgres v2Publicada = await fixture.CriarInstalacaoAsync("pprn", comAgendador: true, Token);
        await BancoTeste.MigrarAteAsync(v2Publicada, v2, tokenCancelamento: Token);

        // Act
        await using AcessoTenantDbContext contextoRuntime = BancoTeste.CriarContexto(v2Publicada.StringConexaoExecucao);
        IdentidadeBancoTenantSnapshot snapshot = await new VerificadorIdentidadeBancoTenant(contextoRuntime).LerAsync(Token);

        // Assert
        Assert.Equal(v2Publicada.IdTenant, snapshot.IdTenant);
        Assert.False(snapshot.PossuiVersaoMigracaoEsperada);
    }

    [Fact]
    public async Task Down_VoltaParaAV2ComAsConcessoesEOsPrivilegiosAnteriores()
    {
        // Arrange: o Down existe para desenvolvimento; não é caminho de recuperação.
        (_, string v2, _) = Cadeia();
        InstalacaoTestePostgres instalacao = await fixture.CriarInstalacaoAsync("pdwn", comAgendador: true, Token);
        await BancoTeste.MigrarAteAsync(instalacao, v2, tokenCancelamento: Token);
        IReadOnlyList<string> runtimeV2 = await InspecaoBancoTeste.LerPrivilegiosAsync(instalacao, instalacao.PapelExecucao);
        IReadOnlyList<string> operadorV2 = await InspecaoBancoTeste.LerPrivilegiosAsync(instalacao, instalacao.PapelOperador);
        await BancoTeste.MigrarAsync(instalacao, tokenCancelamento: Token);

        // Act
        await BancoTeste.MigrarAteAsync(instalacao, v2, tokenCancelamento: Token);

        // Assert
        Assert.True(await ExisteTabelaAsync(instalacao, TabelaConcessoes));
        Assert.Equal(0L, await InspecaoBancoTeste.EscalarAdminAsync<long>(
            instalacao,
            "SELECT count(*) FROM information_schema.columns WHERE table_schema = 'access' AND table_name = 'usuarios' AND column_name = 'CodigoPerfil'"));
        Assert.Equal(runtimeV2, await InspecaoBancoTeste.LerPrivilegiosAsync(instalacao, instalacao.PapelExecucao));
        Assert.Equal(operadorV2, await InspecaoBancoTeste.LerPrivilegiosAsync(instalacao, instalacao.PapelOperador));
    }

    [Fact]
    public async Task NenhumaMigration_InsereContas()
    {
        // Arrange: nenhuma conta nasce pela migration; a promoção é pela CLI.
        InstalacaoTestePostgres instalacao = await fixture.CriarInstalacaoAsync("pscr", comAgendador: true, Token);
        await using AcessoTenantDbContext contexto = new(BancoTeste.CriarOpcoesMigracao(
            instalacao.StringConexaoProprietario, instalacao.IdTenant, instalacao.IdAmbiente, TimeProvider.System));

        // Act
        string script = contexto.GetService<IMigrator>().GenerateScript();

        // Assert
        Assert.Contains("PerfisAdministracaoContas", script, StringComparison.Ordinal);
        Assert.DoesNotMatch(InsercaoContas(), script);
    }

    /// <summary>IDs da inicial, da v2 e dos perfis. Falha com mensagem clara enquanto a migration dos perfis não existir.</summary>
    private static (string Inicial, string V2, string L5) Cadeia()
    {
        IReadOnlyList<string> cadeia = AcessoTenantDbContextFactory.CadeiaConhecida();
        Assert.True(
            cadeia.Count == 3 && cadeia[1].EndsWith(SufixoV2, StringComparison.Ordinal) && cadeia[2].EndsWith(SufixoL5, StringComparison.Ordinal),
            $"Cadeia esperada: inicial + *{SufixoV2} + *{SufixoL5}; atual: {string.Join(", ", cadeia)}.");
        return (cadeia[0], cadeia[1], cadeia[2]);
    }

    [GeneratedRegex("""INSERT\s+INTO\s+"?access"?\."?usuarios"?""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InsercaoContas();

    private static async Task<bool> ExisteTabelaAsync(InstalacaoTestePostgres instalacao, string tabela) =>
        await InspecaoBancoTeste.EscalarAdminAsync<bool>(instalacao, $"SELECT to_regclass('{tabela}') IS NOT NULL");

    /// <summary>
    /// Por conta: perfil, tema, suporte, primeiro acesso e as colunas que nascem nulas (provisória, último
    /// acesso, bloqueio e motivos), numa linha comparável.
    /// </summary>
    private static async Task<IReadOnlyList<string>> LerEstadoContasAsync(InstalacaoTestePostgres instalacao)
    {
        List<string> linhas = [];
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(
            "SELECT \"CodigoPerfil\" || '|' || \"PreferenciaTema\" || '|' || initcap(\"ContaSuporte\"::text) || '|' || " +
            "initcap(\"PrimeiroAcessoConcluido\"::text) || '|' || coalesce(\"SenhaProvisoriaAte\"::text, '') || '|' || " +
            "coalesce(\"UltimoAcessoEm\"::text, '') || '|' || coalesce(\"BloqueadaEm\"::text, '') || '|' || " +
            "coalesce(\"MotivoBloqueio\", '') || '|' || coalesce(\"MotivoDesativacao\", '') || '|' FROM access.usuarios",
            conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync(Token);
        while (await leitor.ReadAsync(Token))
        {
            linhas.Add(leitor.GetString(0));
        }

        Assert.NotEmpty(linhas);
        return linhas;
    }

    private static async Task<string?> LerAsync(InstalacaoTestePostgres instalacao, string sql, Guid id)
    {
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("id", id);
        object? valor = await comando.ExecuteScalarAsync(Token);
        return valor is DBNull or null ? null : (string)valor;
    }

    private static async Task<IReadOnlyList<string>> LerNomesChecksAsync(InstalacaoTestePostgres instalacao, string tabela, string[] sufixos)
    {
        List<string> nomes = [];
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(
            "SELECT c.conname FROM pg_constraint c JOIN pg_class t ON t.oid = c.conrelid " +
            "WHERE t.relname = @tabela AND c.contype = 'c' AND c.conname = ANY(@nomes) ORDER BY c.conname",
            conexao);
        comando.Parameters.AddWithValue("tabela", tabela);
        comando.Parameters.AddWithValue("nomes", sufixos.Select(s => $"ck_{tabela}_{s}").ToArray());
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync(Token);
        while (await leitor.ReadAsync(Token))
        {
            nomes.Add(leitor.GetString(0));
        }

        return nomes;
    }

    /// <summary>
    /// Dados sintéticos da v2 escritos pelo owner: conta ativa, desativada com alteração registrada,
    /// desativada sem alteração, concessões, sessões (válida e revogada) e um registro de cada tipo da v2
    /// (com <c>LimparSessoes</c> do agendador), com os três resultados.
    /// </summary>
    private static async Task<Dictionary<string, Guid>> SemearDadosV2Async(InstalacaoTestePostgres instalacao)
    {
        Dictionary<string, Guid> contas = new(StringComparer.Ordinal)
        {
            ["ativa"] = Guid.CreateVersion7(Agora),
            ["desativadaAlterada"] = Guid.CreateVersion7(Agora.AddMilliseconds(1)),
            ["desativadaSemAlteracao"] = Guid.CreateVersion7(Agora.AddMilliseconds(2)),
        };
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoProprietario);
        await conexao.OpenAsync(Token);

        const string ColunasConta =
            "\"IdUsuario\", \"FkIdTenant\", \"NomeExibicao\", \"EstaAtivo\", \"CriadoEm\", \"TipoAutorCriacao\", \"AutorCriacao\", " +
            "\"IdOperacaoCriacao\", \"AlteradoEm\", \"TipoAutorAlteracao\", \"AutorAlteracao\", \"IdOperacaoAlteracao\", " +
            "\"UserName\", \"NormalizedUserName\", \"Email\", \"NormalizedEmail\", \"EmailConfirmed\", \"PasswordHash\", " +
            "\"SecurityStamp\", \"ConcurrencyStamp\", \"PhoneNumberConfirmed\", \"TwoFactorEnabled\", \"LockoutEnabled\", \"AccessFailedCount\"";
        await ExecutarAsync(
            conexao,
            $"INSERT INTO access.usuarios ({ColunasConta}) VALUES " +
            "(@ativa, @tenant, 'Conta Ativa', true, @agora, 'Operador', 'op', gen_random_uuid(), NULL, NULL, NULL, NULL, " +
            "'ativa@exemplo.invalido', 'ATIVA@EXEMPLO.INVALIDO', 'ativa@exemplo.invalido', 'ATIVA@EXEMPLO.INVALIDO', false, 'hash-a', 'carimbo-a', 'conc-a', false, false, true, 0), " +
            "(@alterada, @tenant, 'Conta Desativada', false, @agora, 'Operador', 'op', gen_random_uuid(), @depois, 'Operador', 'op', gen_random_uuid(), " +
            "'alterada@exemplo.invalido', 'ALTERADA@EXEMPLO.INVALIDO', 'alterada@exemplo.invalido', 'ALTERADA@EXEMPLO.INVALIDO', false, 'hash-b', 'carimbo-b', 'conc-b', false, false, true, 2), " +
            "(@semAlteracao, @tenant, 'Conta Sem Alteracao', false, @agora, 'Operador', 'op', gen_random_uuid(), NULL, NULL, NULL, NULL, " +
            "'sem@exemplo.invalido', 'SEM@EXEMPLO.INVALIDO', 'sem@exemplo.invalido', 'SEM@EXEMPLO.INVALIDO', false, 'hash-c', 'carimbo-c', 'conc-c', false, false, true, 0)",
            comando =>
            {
                comando.Parameters.AddWithValue("ativa", contas["ativa"]);
                comando.Parameters.AddWithValue("alterada", contas["desativadaAlterada"]);
                comando.Parameters.AddWithValue("semAlteracao", contas["desativadaSemAlteracao"]);
                comando.Parameters.AddWithValue("tenant", instalacao.IdTenant);
                comando.Parameters.AddWithValue("depois", Agora.AddHours(1));
            });

        await ExecutarAsync(
            conexao,
            "INSERT INTO access.permissoes_usuario (\"FkIdUsuario\", \"CodigoPermissao\", \"CriadoEm\", \"TipoAutorCriacao\", \"AutorCriacao\", \"IdOperacaoCriacao\") VALUES " +
            "(@ativa, 'foundation.context.read', @agora, 'Operador', 'op', gen_random_uuid()), " +
            "(@alterada, 'teste-sintetico.eco.ler', @agora, 'Operador', 'op', gen_random_uuid())",
            comando =>
            {
                comando.Parameters.AddWithValue("ativa", contas["ativa"]);
                comando.Parameters.AddWithValue("alterada", contas["desativadaAlterada"]);
            });

        await ExecutarAsync(
            conexao,
            "INSERT INTO access.sessoes_autenticacao (\"IdSessao\", \"FkIdUsuario\", \"EpocaAcesso\", \"TicketProtegido\", \"TetoAbsolutoEm\", " +
            "\"JanelaInatividadeMinutos\", \"UltimoUsoEm\", \"RevogadaEm\", \"Versao\", \"CriadoEm\", \"TipoAutorCriacao\", \"AutorCriacao\", " +
            "\"IdOperacaoCriacao\", \"AlteradoEm\", \"TipoAutorAlteracao\", \"AutorAlteracao\", \"IdOperacaoAlteracao\") VALUES " +
            "(gen_random_uuid(), @ativa, gen_random_uuid(), '\\x0102'::bytea, @agora + interval '480 minutes', 30, @agora, NULL, 1, @agora, 'Usuario', @ativa::text, gen_random_uuid(), NULL, NULL, NULL, NULL), " +
            "(gen_random_uuid(), @ativa, gen_random_uuid(), NULL, @agora + interval '480 minutes', 30, @agora, @agora, 2, @agora, 'Usuario', @ativa::text, gen_random_uuid(), @agora, 'Operador', 'op', gen_random_uuid())",
            comando => comando.Parameters.AddWithValue("ativa", contas["ativa"]));

        string[] resultados = ["Sucesso", "Negado", "Falha"];
        for (int i = 0; i < TiposOperacaoV2.Length; i++)
        {
            string tipo = TiposOperacaoV2[i];
            bool limpeza = tipo == "LimparSessoes";
            bool permissao = tipo is "ConcederPermissao" or "RevogarPermissao";
            bool conta = !limpeza && tipo is not ("RevogarTodasSessoes" or "RevisarAcesso");
            int indice = i;
            await ExecutarAsync(
                conexao,
                "INSERT INTO access.operacoes_acesso (\"IdOperacao\", \"IdTenant\", \"IdAmbiente\", \"IdUsuarioAlvo\", \"LoginOperador\", \"PapelExecutor\", " +
                "\"TipoOperacao\", \"CodigoPermissao\", \"RegistradaEm\", \"Resultado\", \"CodigoResultado\", \"RetencaoDias\", \"InstanteCorte\", \"QuantidadeRemovida\") " +
                "VALUES (@id, @tenant, @ambiente, @alvo, @login, @papel, @tipo, @codigo, @registrada, @resultado, @codigoResultado, @retencao, @corte, @removida)",
                comando =>
                {
                    comando.Parameters.AddWithValue("id", Guid.CreateVersion7(Agora.AddSeconds(indice)));
                    comando.Parameters.AddWithValue("tenant", instalacao.IdTenant);
                    comando.Parameters.AddWithValue("ambiente", instalacao.IdAmbiente);
                    comando.Parameters.AddWithValue("alvo", conta ? contas["ativa"] : (object)DBNull.Value);
                    comando.Parameters.AddWithValue("login", limpeza ? instalacao.LoginAgendador : instalacao.LoginOperadorUm);
                    comando.Parameters.AddWithValue("papel", limpeza ? "Agendador" : "Operador");
                    comando.Parameters.AddWithValue("tipo", tipo);
                    comando.Parameters.AddWithValue("codigo", permissao ? "foundation.context.read" : (object)DBNull.Value);
                    comando.Parameters.AddWithValue("registrada", Agora.AddSeconds(indice));
                    comando.Parameters.AddWithValue("resultado", resultados[indice % resultados.Length]);
                    comando.Parameters.AddWithValue("codigoResultado", resultados[indice % resultados.Length].ToUpperInvariant());
                    comando.Parameters.AddWithValue("retencao", limpeza ? 30 : (object)DBNull.Value);
                    comando.Parameters.AddWithValue("corte", limpeza ? Agora.AddDays(-30) : (object)DBNull.Value);
                    comando.Parameters.AddWithValue("removida", limpeza ? 1 : (object)DBNull.Value);
                });
        }

        return contas;
    }

    private static async Task ExecutarAsync(NpgsqlConnection conexao, string sql, Action<NpgsqlCommand> parametros)
    {
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("agora", Agora);
        parametros(comando);
        await comando.ExecuteNonQueryAsync(Token);
    }
}

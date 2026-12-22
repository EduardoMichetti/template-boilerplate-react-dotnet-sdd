using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Platform.Infrastructure.Persistence.TenantAccess.Migrations;

/// <summary>
/// Segunda migration incremental (L5): perfil, tema, senha provisória e estado
/// administrativo nas contas, autoria por conta e colunas por tipo no histórico, remoção das concessões
/// individuais e privilégios novos do runtime (<c>INSERT</c> em <c>usuarios</c> e em <c>operacoes_acesso</c>).
/// Linhas existentes: perfil <c>usuario</c>, tema <c>Sistema</c>, sem suporte, primeiro acesso concluído;
/// <c>DesativadaEm</c> preenchido nas contas inativas. Falha em qualquer passo desfaz a transação inteira e o
/// banco continua na v2. Promover o administrador é passo da CLI, depois da migration.
/// </summary>
public partial class PerfisAdministracaoContas : Migration
{
    private static readonly string[] ColunasSemPadrao = ["CodigoPerfil", "PreferenciaTema", "ContaSuporte", "PrimeiroAcessoConcluido"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // 1. Colunas novas das contas, com os valores das linhas existentes; o modelo não tem valor padrão.
        AdicionarColunasConta(migrationBuilder);
        foreach (string coluna in ColunasSemPadrao)
        {
            migrationBuilder.Sql($"""ALTER TABLE access.usuarios ALTER COLUMN "{coluna}" DROP DEFAULT;""");
        }

        // 2. Contas já desativadas passam a ter o instante da desativação (melhor dado disponível).
        migrationBuilder.Sql("""
            UPDATE access.usuarios
            SET "DesativadaEm" = coalesce("AlteradoEm", "CriadoEm")
            WHERE "EstaAtivo" = false;
            """);

        // 3. Índices e CHECKs das contas, validados sobre as linhas existentes.
        AdicionarIndicesEChecksConta(migrationBuilder);

        // 4. Histórico: autoria por conta, colunas por tipo e CHECKs que substituem os da v2.
        AlterarHistorico(migrationBuilder);

        // 5. Concessões individuais deixam de existir (as permissões vêm do perfil); os GRANTs saem com a tabela.
        migrationBuilder.DropTable(
            name: "permissoes_usuario",
            schema: "access");

        // 6. Privilégios novos do runtime: a interface cria contas e grava o histórico.
        migrationBuilder.Sql("""
            DO $$
            DECLARE
                v_runtime text := current_database() || '_runtime';
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_runtime) THEN
                    RAISE EXCEPTION 'Role % ausente: crie as roles da instalação (init-db.sh/fixture) antes da migration.', v_runtime;
                END IF;

                EXECUTE format('GRANT INSERT ON access.usuarios TO %I', v_runtime);
                EXECUTE format('GRANT INSERT ON access.operacoes_acesso TO %I', v_runtime);
            END
            $$;
            """);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Existe por exigência do EF e para desenvolvimento; não é caminho de recuperação (D63): a volta é pela cópia
    /// pré-atualização. Apaga os registros que a v2 não aceita (autoria por conta e tipos novos), recria a tabela
    /// de concessões vazia com os privilégios da v2 e retira os privilégios novos do runtime.
    /// </remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            DECLARE
                v_runtime text := current_database() || '_runtime';
            BEGIN
                IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_runtime) THEN
                    EXECUTE format('REVOKE INSERT ON access.usuarios, access.operacoes_acesso FROM %I', v_runtime);
                END IF;
            END
            $$;
            """);

        migrationBuilder.Sql("""
            DELETE FROM access.operacoes_acesso
            WHERE "PapelExecutor" = 'Usuario'
               OR "TipoOperacao" IN ('BloquearConta', 'DesbloquearConta', 'TrocarPerfil', 'TrocarPropriaSenha', 'CorrigirDadosConta', 'CorrigirProprioNome');
            """);

        RemoverChecksEIndices(migrationBuilder);
        RemoverColunas(migrationBuilder);
        RestaurarColunasV2(migrationBuilder);
        RecriarConcessoes(migrationBuilder);

        migrationBuilder.Sql("""
            DO $$
            DECLARE
                v_runtime text := current_database() || '_runtime';
                v_operador text := current_database() || '_operador';
            BEGIN
                IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_runtime) THEN
                    EXECUTE format('GRANT SELECT ON access.permissoes_usuario TO %I', v_runtime);
                END IF;
                IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_operador) THEN
                    EXECUTE format('GRANT SELECT, INSERT, DELETE ON access.permissoes_usuario TO %I', v_operador);
                END IF;
            END
            $$;
            """);
    }

    private static void AdicionarColunasConta(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<bool>(
            name: "EstaAtivo",
            schema: "access",
            table: "usuarios",
            type: "boolean",
            nullable: false,
            comment: "Conta habilitada; false nega login e operações protegidas. Acompanha DesativadaEm.",
            oldClrType: typeof(bool),
            oldType: "boolean",
            oldComment: "Conta habilitada; false nega login e operações protegidas.");

        migrationBuilder.AddColumn<string>(
            name: "CodigoPerfil",
            schema: "access",
            table: "usuarios",
            type: "character varying(64)",
            maxLength: 64,
            nullable: false,
            defaultValue: "usuario",
            comment: "Código do perfil de acesso (catálogo em código, não FK); permissões calculadas a cada operação.");

        migrationBuilder.AddColumn<string>(
            name: "PreferenciaTema",
            schema: "access",
            table: "usuarios",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Sistema",
            comment: "Preferência de tema da conta (Sistema, Claro, Escuro).");

        migrationBuilder.AddColumn<bool>(
            name: "ContaSuporte",
            schema: "access",
            table: "usuarios",
            type: "boolean",
            nullable: false,
            defaultValue: false,
            comment: "Conta de suporte do mantenedor, marcada só pela CLI na criação; exige perfil administrador.");

        migrationBuilder.AddColumn<bool>(
            name: "PrimeiroAcessoConcluido",
            schema: "access",
            table: "usuarios",
            type: "boolean",
            nullable: false,
            defaultValue: true,
            comment: "Primeira troca da senha provisória da criação concluída; nunca volta a false.");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "SenhaProvisoriaAte",
            schema: "access",
            table: "usuarios",
            type: "timestamp with time zone",
            nullable: true,
            comment: "Vencimento UTC da senha provisória; nulo = senha definitiva.");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "UltimoAcessoEm",
            schema: "access",
            table: "usuarios",
            type: "timestamp with time zone",
            nullable: true,
            comment: "Instante UTC do último login bem-sucedido; nulo = nunca registrado.");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "BloqueadaEm",
            schema: "access",
            table: "usuarios",
            type: "timestamp with time zone",
            nullable: true,
            comment: "Instante UTC do bloqueio administrativo vigente; nulo = sem bloqueio administrativo.");

        migrationBuilder.AddColumn<string>(
            name: "MotivoBloqueio",
            schema: "access",
            table: "usuarios",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true,
            comment: "Motivo do bloqueio administrativo; só com BloqueadaEm.");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DesativadaEm",
            schema: "access",
            table: "usuarios",
            type: "timestamp with time zone",
            nullable: true,
            comment: "Instante UTC da desativação; nulo = conta não desativada.");

        migrationBuilder.AddColumn<string>(
            name: "MotivoDesativacao",
            schema: "access",
            table: "usuarios",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true,
            comment: "Motivo da desativação; só com DesativadaEm (nulo quando a CLI não informou).");
    }

    private static void AdicionarIndicesEChecksConta(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "ix_usuarios_codigo_perfil",
            schema: "access",
            table: "usuarios",
            column: "CodigoPerfil");

        migrationBuilder.CreateIndex(
            name: "ix_usuarios_nome_exibicao",
            schema: "access",
            table: "usuarios",
            column: "NomeExibicao");

        migrationBuilder.CreateIndex(
            name: "ix_usuarios_ultimo_acesso_em",
            schema: "access",
            table: "usuarios",
            column: "UltimoAcessoEm");

        migrationBuilder.AddCheckConstraint(
            name: "ck_usuarios_bloqueio",
            schema: "access",
            table: "usuarios",
            sql: "\"MotivoBloqueio\" IS NULL OR \"BloqueadaEm\" IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_usuarios_codigo_perfil",
            schema: "access",
            table: "usuarios",
            sql: "\"CodigoPerfil\" ~ '^[a-z][a-z0-9-]*$'");

        migrationBuilder.AddCheckConstraint(
            name: "ck_usuarios_desativacao",
            schema: "access",
            table: "usuarios",
            sql: "\"EstaAtivo\" = (\"DesativadaEm\" IS NULL) AND (\"MotivoDesativacao\" IS NULL OR \"DesativadaEm\" IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_usuarios_motivo_bloqueio",
            schema: "access",
            table: "usuarios",
            sql: "\"MotivoBloqueio\" IS NULL OR \"MotivoBloqueio\" IN ('Desligamento', 'Afastamento', 'SuspeitaUsoIndevido', 'Outro')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_usuarios_motivo_desativacao",
            schema: "access",
            table: "usuarios",
            sql: "\"MotivoDesativacao\" IS NULL OR \"MotivoDesativacao\" IN ('Desligamento', 'Afastamento', 'SuspeitaUsoIndevido', 'Outro')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_usuarios_preferencia_tema",
            schema: "access",
            table: "usuarios",
            sql: "\"PreferenciaTema\" IN ('Sistema', 'Claro', 'Escuro')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_usuarios_suporte_administrador",
            schema: "access",
            table: "usuarios",
            sql: "NOT \"ContaSuporte\" OR \"CodigoPerfil\" = 'administrador'");
    }

    private static void AlterarHistorico(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_operacoes_acesso_login_operador",
            schema: "access",
            table: "operacoes_acesso");

        migrationBuilder.DropCheckConstraint(
            name: "ck_operacoes_acesso_papel_executor",
            schema: "access",
            table: "operacoes_acesso");

        migrationBuilder.DropCheckConstraint(
            name: "ck_operacoes_acesso_tipo_operacao",
            schema: "access",
            table: "operacoes_acesso");

        migrationBuilder.AlterTable(
            name: "operacoes_acesso",
            schema: "access",
            comment: "Histórico append-only das operações de contas e sessões, da CLI, do agendador e da interface.",
            oldComment: "Histórico append-only das operações restritas de contas, permissões e sessões.");

        migrationBuilder.AlterColumn<string>(
            name: "PapelExecutor",
            schema: "access",
            table: "operacoes_acesso",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            comment: "Papel do executor: grupo PostgreSQL do login (Operador, Agendador; Agendador só em LimparSessoes) ou conta autenticada (Usuario).",
            oldClrType: typeof(string),
            oldType: "character varying(16)",
            oldMaxLength: 16,
            oldComment: "Papel do executor pelo grupo PostgreSQL do login (Operador, Agendador); Agendador só em LimparSessoes.");

        migrationBuilder.AlterColumn<string>(
            name: "LoginOperador",
            schema: "access",
            table: "operacoes_acesso",
            type: "character varying(128)",
            maxLength: 128,
            nullable: true,
            comment: "Login PostgreSQL individual autenticado do operador ou do agendador; nulo quando a autoria é Usuario.",
            oldClrType: typeof(string),
            oldType: "character varying(128)",
            oldMaxLength: 128,
            oldComment: "Login PostgreSQL individual autenticado do operador.");

        migrationBuilder.AddColumn<Guid>(
            name: "IdUsuarioAutor",
            schema: "access",
            table: "operacoes_acesso",
            type: "uuid",
            nullable: true,
            comment: "Conta autenticada autora (referência sem FK), só com PapelExecutor = Usuario.");

        migrationBuilder.AddColumn<string>(
            name: "CodigoPerfilAnterior",
            schema: "access",
            table: "operacoes_acesso",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true,
            comment: "Perfil anterior, só em TrocarPerfil.");

        migrationBuilder.AddColumn<string>(
            name: "CodigoPerfilNovo",
            schema: "access",
            table: "operacoes_acesso",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true,
            comment: "Perfil atribuído, só em CriarConta e TrocarPerfil.");

        migrationBuilder.AddColumn<string>(
            name: "MotivoSituacao",
            schema: "access",
            table: "operacoes_acesso",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true,
            comment: "Motivo do bloqueio ou da desativação, só em BloquearConta e DesativarConta; obrigatório quando a autoria é Usuario.");

        migrationBuilder.AddColumn<string>(
            name: "NomeAnterior",
            schema: "access",
            table: "operacoes_acesso",
            type: "character varying(120)",
            maxLength: 120,
            nullable: true,
            comment: "Nome anterior, só em CorrigirDadosConta e CorrigirProprioNome; dado pessoal.");

        migrationBuilder.AddColumn<string>(
            name: "NomeNovo",
            schema: "access",
            table: "operacoes_acesso",
            type: "character varying(120)",
            maxLength: 120,
            nullable: true,
            comment: "Nome novo, só em CorrigirDadosConta e CorrigirProprioNome; dado pessoal.");

        migrationBuilder.AddColumn<string>(
            name: "EmailAnterior",
            schema: "access",
            table: "operacoes_acesso",
            type: "character varying(254)",
            maxLength: 254,
            nullable: true,
            comment: "E-mail anterior, só em CorrigirDadosConta; dado pessoal.");

        migrationBuilder.AddColumn<string>(
            name: "EmailNovo",
            schema: "access",
            table: "operacoes_acesso",
            type: "character varying(254)",
            maxLength: 254,
            nullable: true,
            comment: "E-mail novo, só em CorrigirDadosConta; dado pessoal.");

        migrationBuilder.CreateIndex(
            name: "ix_operacoes_acesso_id_usuario_autor_registrada_em",
            schema: "access",
            table: "operacoes_acesso",
            columns: new[] { "IdUsuarioAutor", "RegistradaEm" });

        migrationBuilder.AddCheckConstraint(
            name: "ck_operacoes_acesso_correcao",
            schema: "access",
            table: "operacoes_acesso",
            sql: "((\"NomeAnterior\" IS NULL) = (\"NomeNovo\" IS NULL)) AND ((\"EmailAnterior\" IS NULL) = (\"EmailNovo\" IS NULL)) AND (\"NomeNovo\" IS NULL OR \"TipoOperacao\" IN ('CorrigirDadosConta', 'CorrigirProprioNome')) AND (\"EmailNovo\" IS NULL OR \"TipoOperacao\" = 'CorrigirDadosConta') AND (\"TipoOperacao\" <> 'CorrigirDadosConta' OR \"Resultado\" <> 'Sucesso' OR \"NomeNovo\" IS NOT NULL OR \"EmailNovo\" IS NOT NULL) AND (\"TipoOperacao\" <> 'CorrigirProprioNome' OR \"Resultado\" <> 'Sucesso' OR \"NomeNovo\" IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_operacoes_acesso_login_operador",
            schema: "access",
            table: "operacoes_acesso",
            sql: "\"LoginOperador\" IS NULL OR char_length(\"LoginOperador\") BETWEEN 1 AND 128");

        migrationBuilder.AddCheckConstraint(
            name: "ck_operacoes_acesso_motivo",
            schema: "access",
            table: "operacoes_acesso",
            sql: "(\"MotivoSituacao\" IS NULL OR (\"TipoOperacao\" IN ('BloquearConta', 'DesativarConta') AND \"MotivoSituacao\" IN ('Desligamento', 'Afastamento', 'SuspeitaUsoIndevido', 'Outro'))) AND NOT (\"Resultado\" = 'Sucesso' AND \"PapelExecutor\" = 'Usuario' AND \"TipoOperacao\" IN ('BloquearConta', 'DesativarConta') AND \"MotivoSituacao\" IS NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_operacoes_acesso_papel_executor",
            schema: "access",
            table: "operacoes_acesso",
            sql: "\"PapelExecutor\" IN ('Operador', 'Agendador', 'Usuario') AND ((\"PapelExecutor\" = 'Operador' AND \"LoginOperador\" IS NOT NULL AND \"IdUsuarioAutor\" IS NULL) OR (\"PapelExecutor\" = 'Agendador' AND \"LoginOperador\" IS NOT NULL AND \"IdUsuarioAutor\" IS NULL AND \"TipoOperacao\" = 'LimparSessoes') OR (\"PapelExecutor\" = 'Usuario' AND \"IdUsuarioAutor\" IS NOT NULL AND \"LoginOperador\" IS NULL AND \"TipoOperacao\" NOT IN ('LimparSessoes', 'RevogarTodasSessoes', 'RevisarAcesso', 'ConcederPermissao', 'RevogarPermissao')))");

        migrationBuilder.AddCheckConstraint(
            name: "ck_operacoes_acesso_perfil",
            schema: "access",
            table: "operacoes_acesso",
            sql: "(\"TipoOperacao\" IN ('CriarConta', 'TrocarPerfil') OR (\"CodigoPerfilAnterior\" IS NULL AND \"CodigoPerfilNovo\" IS NULL)) AND (\"TipoOperacao\" <> 'CriarConta' OR \"CodigoPerfilAnterior\" IS NULL) AND (\"TipoOperacao\" <> 'TrocarPerfil' OR \"Resultado\" <> 'Sucesso' OR (\"CodigoPerfilAnterior\" IS NOT NULL AND \"CodigoPerfilNovo\" IS NOT NULL))");

        migrationBuilder.AddCheckConstraint(
            name: "ck_operacoes_acesso_tipo_operacao",
            schema: "access",
            table: "operacoes_acesso",
            sql: "\"TipoOperacao\" IN ('CriarConta', 'DesativarConta', 'ReativarConta', 'RedefinirSenha', 'RevogarSessoes', 'ConcederPermissao', 'RevogarPermissao', 'LimparSessoes', 'RevogarTodasSessoes', 'RevisarAcesso', 'BloquearConta', 'DesbloquearConta', 'TrocarPerfil', 'TrocarPropriaSenha', 'CorrigirDadosConta', 'CorrigirProprioNome')");
    }

    private static void RemoverChecksEIndices(MigrationBuilder migrationBuilder)
    {
        foreach (string indice in new[] { "ix_usuarios_codigo_perfil", "ix_usuarios_nome_exibicao", "ix_usuarios_ultimo_acesso_em" })
        {
            migrationBuilder.DropIndex(name: indice, schema: "access", table: "usuarios");
        }

        foreach (string check in new[]
                 {
                     "ck_usuarios_bloqueio", "ck_usuarios_codigo_perfil", "ck_usuarios_desativacao", "ck_usuarios_motivo_bloqueio",
                     "ck_usuarios_motivo_desativacao", "ck_usuarios_preferencia_tema", "ck_usuarios_suporte_administrador",
                 })
        {
            migrationBuilder.DropCheckConstraint(name: check, schema: "access", table: "usuarios");
        }

        migrationBuilder.DropIndex(
            name: "ix_operacoes_acesso_id_usuario_autor_registrada_em",
            schema: "access",
            table: "operacoes_acesso");

        foreach (string check in new[]
                 {
                     "ck_operacoes_acesso_correcao", "ck_operacoes_acesso_login_operador", "ck_operacoes_acesso_motivo",
                     "ck_operacoes_acesso_papel_executor", "ck_operacoes_acesso_perfil", "ck_operacoes_acesso_tipo_operacao",
                 })
        {
            migrationBuilder.DropCheckConstraint(name: check, schema: "access", table: "operacoes_acesso");
        }
    }

    private static void RemoverColunas(MigrationBuilder migrationBuilder)
    {
        foreach (string coluna in new[]
                 {
                     "BloqueadaEm", "CodigoPerfil", "ContaSuporte", "DesativadaEm", "MotivoBloqueio", "MotivoDesativacao",
                     "PreferenciaTema", "PrimeiroAcessoConcluido", "SenhaProvisoriaAte", "UltimoAcessoEm",
                 })
        {
            migrationBuilder.DropColumn(name: coluna, schema: "access", table: "usuarios");
        }

        foreach (string coluna in new[]
                 {
                     "CodigoPerfilAnterior", "CodigoPerfilNovo", "EmailAnterior", "EmailNovo", "IdUsuarioAutor", "MotivoSituacao",
                     "NomeAnterior", "NomeNovo",
                 })
        {
            migrationBuilder.DropColumn(name: coluna, schema: "access", table: "operacoes_acesso");
        }
    }

    private static void RestaurarColunasV2(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterTable(
            name: "operacoes_acesso",
            schema: "access",
            comment: "Histórico append-only das operações restritas de contas, permissões e sessões.",
            oldComment: "Histórico append-only das operações de contas e sessões, da CLI, do agendador e da interface.");

        migrationBuilder.AlterColumn<bool>(
            name: "EstaAtivo",
            schema: "access",
            table: "usuarios",
            type: "boolean",
            nullable: false,
            comment: "Conta habilitada; false nega login e operações protegidas.",
            oldClrType: typeof(bool),
            oldType: "boolean",
            oldComment: "Conta habilitada; false nega login e operações protegidas. Acompanha DesativadaEm.");

        migrationBuilder.AlterColumn<string>(
            name: "PapelExecutor",
            schema: "access",
            table: "operacoes_acesso",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            comment: "Papel do executor pelo grupo PostgreSQL do login (Operador, Agendador); Agendador só em LimparSessoes.",
            oldClrType: typeof(string),
            oldType: "character varying(16)",
            oldMaxLength: 16,
            oldComment: "Papel do executor: grupo PostgreSQL do login (Operador, Agendador; Agendador só em LimparSessoes) ou conta autenticada (Usuario).");

        // Sem linhas com login nulo depois do DELETE acima; a v2 não tem valor padrão.
        migrationBuilder.Sql("""ALTER TABLE access.operacoes_acesso ALTER COLUMN "LoginOperador" SET NOT NULL;""");
        migrationBuilder.Sql("""COMMENT ON COLUMN access.operacoes_acesso."LoginOperador" IS 'Login PostgreSQL individual autenticado do operador.';""");

        migrationBuilder.AddCheckConstraint(
            name: "ck_operacoes_acesso_login_operador",
            schema: "access",
            table: "operacoes_acesso",
            sql: "char_length(\"LoginOperador\") BETWEEN 1 AND 128");

        migrationBuilder.AddCheckConstraint(
            name: "ck_operacoes_acesso_papel_executor",
            schema: "access",
            table: "operacoes_acesso",
            sql: "\"PapelExecutor\" IN ('Operador', 'Agendador') AND (\"PapelExecutor\" = 'Operador' OR \"TipoOperacao\" = 'LimparSessoes')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_operacoes_acesso_tipo_operacao",
            schema: "access",
            table: "operacoes_acesso",
            sql: "\"TipoOperacao\" IN ('CriarConta', 'DesativarConta', 'ReativarConta', 'RedefinirSenha', 'RevogarSessoes', 'ConcederPermissao', 'RevogarPermissao', 'LimparSessoes', 'RevogarTodasSessoes', 'RevisarAcesso')");
    }

    private static void RecriarConcessoes(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "permissoes_usuario",
            schema: "access",
            columns: table => new
            {
                FkIdUsuario = table.Column<Guid>(type: "uuid", nullable: false, comment: "FK para a conta que recebeu a concessão."),
                CodigoPermissao = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, comment: "Código do catálogo CodigosPermissao (exceção registrada: compõe a PK)."),
                AlteradoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Instante UTC da última alteração efetiva; nulo se nunca alterado."),
                AutorAlteracao = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true, comment: "Referência textual do autor da última alteração; nula para Anonimo ou sem alteração."),
                AutorCriacao = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true, comment: "Referência textual do autor da criação; nula somente para Anonimo."),
                CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante UTC da criação (microssegundos), do TimeProvider da operação."),
                IdOperacaoAlteracao = table.Column<Guid>(type: "uuid", nullable: true, comment: "UUID de correlação da última alteração; obrigatório quando AlteradoEm está preenchido."),
                IdOperacaoCriacao = table.Column<Guid>(type: "uuid", nullable: false, comment: "UUID de correlação da operação que criou o registro."),
                TipoAutorAlteracao = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true, comment: "Tipo do autor da última alteração; nulo se nunca alterado."),
                TipoAutorCriacao = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, comment: "Tipo do autor da criação (Operador, Usuario, Sistema, Anonimo).")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_permissoes_usuario", x => new { x.FkIdUsuario, x.CodigoPermissao });
                table.CheckConstraint("ck_permissoes_usuario_auditoria_alteracao", "(\"AlteradoEm\" IS NULL AND \"TipoAutorAlteracao\" IS NULL AND \"AutorAlteracao\" IS NULL AND \"IdOperacaoAlteracao\" IS NULL) OR (\"AlteradoEm\" IS NOT NULL AND \"TipoAutorAlteracao\" IS NOT NULL AND \"IdOperacaoAlteracao\" IS NOT NULL AND (\"TipoAutorAlteracao\" = 'Anonimo') = (\"AutorAlteracao\" IS NULL))");
                table.CheckConstraint("ck_permissoes_usuario_auditoria_criacao", "(\"TipoAutorCriacao\" = 'Anonimo') = (\"AutorCriacao\" IS NULL)");
                table.CheckConstraint("ck_permissoes_usuario_codigo_permissao", "\"CodigoPermissao\" ~ '^[a-z][a-z0-9-]*(\\.[a-z][a-z0-9]*)+$' AND char_length(\"CodigoPermissao\") <= 128");
                table.CheckConstraint("ck_permissoes_usuario_imutavel", "\"AlteradoEm\" IS NULL AND \"TipoAutorAlteracao\" IS NULL AND \"AutorAlteracao\" IS NULL AND \"IdOperacaoAlteracao\" IS NULL");
                table.CheckConstraint("ck_permissoes_usuario_tipo_autor_alteracao", "\"TipoAutorAlteracao\" IS NULL OR \"TipoAutorAlteracao\" IN ('Operador', 'Usuario', 'Sistema', 'Anonimo')");
                table.CheckConstraint("ck_permissoes_usuario_tipo_autor_criacao", "\"TipoAutorCriacao\" IN ('Operador', 'Usuario', 'Sistema', 'Anonimo')");
                table.ForeignKey(
                    name: "fk_permissoes_usuario_usuarios",
                    column: x => x.FkIdUsuario,
                    principalSchema: "access",
                    principalTable: "usuarios",
                    principalColumn: "IdUsuario",
                    onDelete: ReferentialAction.Restrict);
            },
            comment: "Concessões imutáveis de permissões do catálogo às contas locais.");
    }
}

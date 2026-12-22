namespace Platform.IntegrationTests.Load;

using System.Data.Common;
using System.Net;
using System.Text.Json;
using App.Api.Access;
using App.Api.Diagnostics;
using App.Api.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Platform.Application.Access;
using Platform.Application.Access.Ports;
using Platform.Application.Access.UseCases;
using Platform.Domain.Results;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.IntegrationTests.Fixtures;

/// <summary>
/// DTO do corpo para gravação de registro sintético de teste de carga.
/// Não usa o prefixo Requisicao para não exigir validador de produção.
/// </summary>
/// <param name="Valor">Valor textual do registro.</param>
public sealed record DadosRegistroSintetico(string Valor);

/// <summary>
/// DTO de resposta do registro sintético.
/// </summary>
/// <param name="Id">Id do registro.</param>
/// <param name="Valor">Valor textual.</param>
public sealed record RespostaRegistroSintetico(Guid Id, string Valor);

/// <summary>
/// Suporte exclusivo para o teste de carga concorrente isolada.
/// </summary>
public static class SuporteCargaSintetica
{
    /// <summary>
    /// Prepara o schema e a tabela sintética com o owner da instalação e concede privilégios ao runtime.
    /// </summary>
    /// <param name="instalacao">Instalação alvo.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    public static async Task PrepararTabelaSinteticaAsync(InstalacaoTestePostgres instalacao, CancellationToken tokenCancelamento = default)
    {
        ArgumentNullException.ThrowIfNull(instalacao);

        await using NpgsqlConnection conexaoOwner = new(instalacao.StringConexaoProprietario);
        await conexaoOwner.OpenAsync(tokenCancelamento);

        string sql = $"""
            CREATE SCHEMA IF NOT EXISTS teste_sc003;
            CREATE TABLE IF NOT EXISTS teste_sc003.registros_sinteticos (
                "IdRegistro" uuid PRIMARY KEY,
                "Valor" text NOT NULL,
                "GravadoEm" timestamp with time zone NOT NULL
            );
            GRANT USAGE ON SCHEMA teste_sc003 TO {instalacao.PapelExecucao};
            GRANT SELECT, INSERT, UPDATE ON teste_sc003.registros_sinteticos TO {instalacao.PapelExecucao};
            """;

        await using NpgsqlCommand comando = new(sql, conexaoOwner);
        await comando.ExecuteNonQueryAsync(tokenCancelamento);
    }

    /// <summary>
    /// Insere contas sintéticas em lote com o owner: nomes e e-mails variados com a marca, perfis,
    /// situações e últimos acessos distribuídos, sem senha (nenhuma entra). Ids v7 em ordem.
    /// </summary>
    /// <param name="instalacao">Instalação.</param>
    /// <param name="quantidade">Quantidade de contas.</param>
    /// <param name="marca">Marca no nome e no e-mail.</param>
    /// <param name="agora">Instante de referência.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Tarefa.</returns>
    public static async Task InserirContasSinteticasAsync(
        InstalacaoTestePostgres instalacao,
        int quantidade,
        string marca,
        DateTimeOffset agora,
        CancellationToken tokenCancelamento = default)
    {
        ArgumentNullException.ThrowIfNull(instalacao);
        await using NpgsqlConnection conexaoOwner = new(instalacao.StringConexaoProprietario);
        await conexaoOwner.OpenAsync(tokenCancelamento);
        await using NpgsqlBinaryImporter importador = await conexaoOwner.BeginBinaryImportAsync(
            """
            COPY access.usuarios ("IdUsuario", "FkIdTenant", "UserName", "NormalizedUserName", "Email", "NormalizedEmail",
                "EmailConfirmed", "SecurityStamp", "ConcurrencyStamp", "PhoneNumberConfirmed", "TwoFactorEnabled",
                "LockoutEnabled", "AccessFailedCount", "NomeExibicao", "EstaAtivo", "CodigoPerfil", "PreferenciaTema",
                "ContaSuporte", "PrimeiroAcessoConcluido", "UltimoAcessoEm", "DesativadaEm", "CriadoEm",
                "TipoAutorCriacao", "AutorCriacao", "IdOperacaoCriacao")
            FROM STDIN (FORMAT BINARY)
            """,
            tokenCancelamento);
        string[] nomes = ["Ana", "Bruno", "Carla", "Diego", "Elisa", "Fabio", "Gabriela", "Heitor", "Iara", "Joao"];
        string[] sobrenomes = ["Silva", "Souza", "Lima", "Costa", "Rocha", "Alves", "Nunes", "Pires"];
        Guid idOperacao = Guid.CreateVersion7(agora);
        for (int i = 0; i < quantidade; i++)
        {
            string email = $"{nomes[i % nomes.Length].ToLowerInvariant()}.{i:D5}.{marca}@exemplo.test";
            bool desativada = i % 17 == 0;
            await importador.StartRowAsync(tokenCancelamento);
            await importador.WriteAsync(Guid.CreateVersion7(agora.AddMilliseconds(i)), NpgsqlTypes.NpgsqlDbType.Uuid, tokenCancelamento);
            await importador.WriteAsync(instalacao.IdTenant, NpgsqlTypes.NpgsqlDbType.Uuid, tokenCancelamento);
            await importador.WriteAsync(email, tokenCancelamento);
            await importador.WriteAsync(email.ToUpperInvariant(), tokenCancelamento);
            await importador.WriteAsync(email, tokenCancelamento);
            await importador.WriteAsync(email.ToUpperInvariant(), tokenCancelamento);
            await importador.WriteAsync(false, tokenCancelamento);
            await importador.WriteAsync($"carimbo{i}", tokenCancelamento);
            await importador.WriteAsync($"concorrencia{i}", tokenCancelamento);
            await importador.WriteAsync(false, tokenCancelamento);
            await importador.WriteAsync(false, tokenCancelamento);
            await importador.WriteAsync(true, tokenCancelamento);
            await importador.WriteAsync(0, tokenCancelamento);
            await importador.WriteAsync($"{nomes[i % nomes.Length]} {sobrenomes[i % sobrenomes.Length]} {marca} {i:D5}", tokenCancelamento);
            await importador.WriteAsync(!desativada, tokenCancelamento);
            await importador.WriteAsync(i % 50 == 0 ? "administrador" : "usuario", tokenCancelamento);
            await importador.WriteAsync("Sistema", tokenCancelamento);
            await importador.WriteAsync(false, tokenCancelamento);
            await importador.WriteAsync(i % 9 != 0, tokenCancelamento);
            if (i % 4 == 0)
            {
                await importador.WriteNullAsync(tokenCancelamento);
            }
            else
            {
                await importador.WriteAsync(agora.AddDays(-(i % 200)).UtcDateTime, NpgsqlTypes.NpgsqlDbType.TimestampTz, tokenCancelamento);
            }

            if (desativada)
            {
                await importador.WriteAsync(agora.UtcDateTime, NpgsqlTypes.NpgsqlDbType.TimestampTz, tokenCancelamento);
            }
            else
            {
                await importador.WriteNullAsync(tokenCancelamento);
            }

            await importador.WriteAsync(agora.UtcDateTime, NpgsqlTypes.NpgsqlDbType.TimestampTz, tokenCancelamento);
            await importador.WriteAsync("Operador", tokenCancelamento);
            await importador.WriteAsync("carga-sintetica", tokenCancelamento);
            await importador.WriteAsync(idOperacao, NpgsqlTypes.NpgsqlDbType.Uuid, tokenCancelamento);
        }

        await importador.CompleteAsync(tokenCancelamento);
        await importador.DisposeAsync();
        await using NpgsqlCommand analise = new("ANALYZE access.usuarios", conexaoOwner);
        await analise.ExecuteNonQueryAsync(tokenCancelamento);
    }
}

/// <summary>
/// Configurador das rotas sintéticas GET e POST sob /api/v1/teste-sc003/registros/{id}.
/// Exige a mesma validação de tenant, sessão e permissão foundation.context.read das rotas reais.
/// </summary>
public sealed class ConfiguradorRotasCargaSintetica : IConfiguradorRotasTeste
{
    /// <inheritdoc />
    public void Configurar(RouteGroupBuilder grupo)
    {
        ArgumentNullException.ThrowIfNull(grupo);

        RouteGroupBuilder grupoSintetico = grupo.MapGroup("/teste-sc003/registros")
            .WithMetadata(new RotaAcessoL2());

        grupoSintetico.MapPost("/{id:guid}", async (
            Guid id,
            [FromBody] DadosRegistroSintetico corpo,
            HttpContext contexto,
            EstadoRequisicaoAcesso estado,
            CasoUsoConsultarContexto casoUsoContexto,
            AcessoTenantDbContext db,
            TimeProvider relogio,
            CancellationToken ct) =>
        {
            if (estado.Sessao is not { } sessao)
            {
                return ConfiguracaoProblemDetails.Resultado(ErrosAcesso.AutenticacaoNecessaria);
            }

            Resultado<ContextoAcesso> autorizacao = await casoUsoContexto.ExecutarAsync(sessao, ct);
            if (!autorizacao.EhSucesso)
            {
                return ConfiguracaoProblemDetails.Resultado(autorizacao.Erro!);
            }

            DateTimeOffset agora = relogio.GetUtcNow();

            DbConnection conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
            {
                await db.Database.OpenConnectionAsync(ct);
            }

            await using DbCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO teste_sc003.registros_sinteticos ("IdRegistro", "Valor", "GravadoEm")
                VALUES (@id, @valor, @agora)
                ON CONFLICT ("IdRegistro") DO UPDATE
                SET "Valor" = EXCLUDED."Valor", "GravadoEm" = EXCLUDED."GravadoEm";
                """;

            DbParameter pId = cmd.CreateParameter();
            pId.ParameterName = "@id";
            pId.Value = id;
            cmd.Parameters.Add(pId);

            DbParameter pValor = cmd.CreateParameter();
            pValor.ParameterName = "@valor";
            pValor.Value = corpo.Valor;
            cmd.Parameters.Add(pValor);

            DbParameter pAgora = cmd.CreateParameter();
            pAgora.ParameterName = "@agora";
            pAgora.Value = agora;
            cmd.Parameters.Add(pAgora);

            await cmd.ExecuteNonQueryAsync(ct);

            contexto.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new RespostaRegistroSintetico(id, corpo.Valor));
        });

        grupoSintetico.MapGet("/{id:guid}", async (
            Guid id,
            HttpContext contexto,
            EstadoRequisicaoAcesso estado,
            CasoUsoConsultarContexto casoUsoContexto,
            AcessoTenantDbContext db,
            CancellationToken ct) =>
        {
            if (estado.Sessao is not { } sessao)
            {
                return ConfiguracaoProblemDetails.Resultado(ErrosAcesso.AutenticacaoNecessaria);
            }

            Resultado<ContextoAcesso> autorizacao = await casoUsoContexto.ExecutarAsync(sessao, ct);
            if (!autorizacao.EhSucesso)
            {
                return ConfiguracaoProblemDetails.Resultado(autorizacao.Erro!);
            }

            DbConnection conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
            {
                await db.Database.OpenConnectionAsync(ct);
            }

            await using DbCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT \"Valor\" FROM teste_sc003.registros_sinteticos WHERE \"IdRegistro\" = @id;";

            DbParameter pId = cmd.CreateParameter();
            pId.ParameterName = "@id";
            pId.Value = id;
            cmd.Parameters.Add(pId);

            await using DbDataReader reader = await cmd.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct))
            {
                return Results.NotFound();
            }

            string valor = reader.GetString(0);
            contexto.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new RespostaRegistroSintetico(id, valor));
        });
    }
}

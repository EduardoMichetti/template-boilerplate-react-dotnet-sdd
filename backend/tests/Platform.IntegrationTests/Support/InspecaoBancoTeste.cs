namespace Platform.IntegrationTests.Support;

using Npgsql;
using Platform.IntegrationTests.Fixtures;
using Xunit;

/// <summary>
/// Leituras de catálogo usadas pelos testes de migration (padrão das migrations incrementais): histórico de migrations,
/// privilégios efetivos por papel, colunas e impressão (contagem + hash) das tabelas da aplicação.
/// Todas pela conexão de administrador do contêiner.
/// </summary>
public static class InspecaoBancoTeste
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>
    /// IDs aplicados em <c>foundation.__EFMigrationsHistory</c>, em ordem.
    /// </summary>
    /// <param name="instalacao">Instalação.</param>
    /// <returns>IDs das migrations aplicadas.</returns>
    public static async Task<IReadOnlyList<string>> LerHistoricoAsync(InstalacaoTestePostgres instalacao)
    {
        List<string> ids = [];
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(
            "SELECT \"MigrationId\" FROM foundation.\"__EFMigrationsHistory\" ORDER BY \"MigrationId\"", conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync(Token);
        while (await leitor.ReadAsync(Token))
        {
            ids.Add(leitor.GetString(0));
        }

        return ids;
    }

    /// <summary>
    /// Privilégios efetivos do papel (diretos, herdados e de PUBLIC) nos esquemas da aplicação: por tabela,
    /// por sequência e nos esquemas, no formato <c>esquema.tabela:PRIVILEGIO</c>, ordenados. Comparar o
    /// conjunto inteiro garante “exatamente” e não só “pelo menos”.
    /// </summary>
    /// <param name="instalacao">Instalação.</param>
    /// <param name="papel">Papel PostgreSQL.</param>
    /// <returns>Privilégios ordenados.</returns>
    public static async Task<IReadOnlyList<string>> LerPrivilegiosAsync(InstalacaoTestePostgres instalacao, string papel)
    {
        const string Sql = """
            SELECT item FROM (
                SELECT n.nspname || '.' || c.relname || ':' || p AS item
                FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                CROSS JOIN unnest(ARRAY['SELECT', 'INSERT', 'UPDATE', 'REFERENCES']) AS p
                WHERE n.nspname IN ('foundation', 'access') AND c.relkind IN ('r', 'p', 'v', 'm', 'f')
                  AND has_any_column_privilege(@papel::name, c.oid, p)
                UNION ALL
                SELECT n.nspname || '.' || c.relname || ':' || p
                FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                CROSS JOIN unnest(ARRAY['DELETE', 'TRUNCATE', 'TRIGGER']) AS p
                WHERE n.nspname IN ('foundation', 'access') AND c.relkind IN ('r', 'p', 'v', 'm', 'f')
                  AND has_table_privilege(@papel::name, c.oid, p)
                UNION ALL
                SELECT n.nspname || '.' || c.relname || ':' || p
                FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                CROSS JOIN unnest(ARRAY['USAGE', 'SELECT', 'UPDATE']) AS p
                WHERE n.nspname IN ('foundation', 'access') AND c.relkind = 'S'
                  AND has_sequence_privilege(@papel::name, c.oid, p)
                UNION ALL
                SELECT 'schema.' || s || ':' || p
                FROM unnest(ARRAY['foundation', 'access']) AS s CROSS JOIN unnest(ARRAY['USAGE', 'CREATE']) AS p
                WHERE has_schema_privilege(@papel::name, s, p)
            ) privilegios
            """;
        List<string> itens = [];
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(Sql, conexao);
        comando.Parameters.AddWithValue("papel", papel);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync(Token);
        while (await leitor.ReadAsync(Token))
        {
            itens.Add(leitor.GetString(0));
        }

        return Ordenar(itens);
    }

    /// <summary>
    /// Colunas de cada tabela da aplicação (fora o histórico de migrations), para imprimir os mesmos dados depois.
    /// </summary>
    /// <param name="instalacao">Instalação.</param>
    /// <returns>Tabela (<c>esquema.tabela</c>) → colunas na ordem física.</returns>
    public static async Task<Dictionary<string, IReadOnlyList<string>>> LerColunasAsync(InstalacaoTestePostgres instalacao)
    {
        Dictionary<string, List<string>> colunas = new(StringComparer.Ordinal);
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(
            "SELECT table_schema || '.' || table_name, column_name FROM information_schema.columns " +
            "WHERE table_schema IN ('foundation', 'access') AND table_name <> '__EFMigrationsHistory' " +
            "ORDER BY table_schema, table_name, ordinal_position",
            conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync(Token);
        while (await leitor.ReadAsync(Token))
        {
            string tabela = leitor.GetString(0);
            if (!colunas.TryGetValue(tabela, out List<string>? lista))
            {
                lista = [];
                colunas[tabela] = lista;
            }

            lista.Add(leitor.GetString(1));
        }

        return colunas.ToDictionary(par => par.Key, par => (IReadOnlyList<string>)par.Value, StringComparer.Ordinal);
    }

    /// <summary>
    /// Contagem e hash de todas as linhas de cada tabela, só com as colunas informadas.
    /// </summary>
    /// <param name="instalacao">Instalação.</param>
    /// <param name="colunas">Tabela → colunas a imprimir.</param>
    /// <returns>Tabela → <c>contagem:md5</c>.</returns>
    public static async Task<Dictionary<string, string>> ImprimirAsync(
        InstalacaoTestePostgres instalacao, IReadOnlyDictionary<string, IReadOnlyList<string>> colunas)
    {
        Dictionary<string, string> impressao = new(StringComparer.Ordinal);
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        foreach ((string tabela, IReadOnlyList<string> nomes) in colunas)
        {
            string lista = string.Join(", ", nomes.Select(nome => $"\"{nome}\""));
            string[] partes = tabela.Split('.');
            await using NpgsqlCommand comando = new(
                $"SELECT count(*)::text || ':' || coalesce(md5(string_agg(linha, '|' ORDER BY linha)), '-') " +
                $"FROM (SELECT ROW({lista})::text AS linha FROM \"{partes[0]}\".\"{partes[1]}\") linhas",
                conexao);
            impressao[tabela] = (string)(await comando.ExecuteScalarAsync(Token))!;
        }

        return impressao;
    }

    /// <summary>
    /// Valor escalar de uma consulta pela conexão de administrador.
    /// </summary>
    /// <typeparam name="T">Tipo do valor.</typeparam>
    /// <param name="instalacao">Instalação.</param>
    /// <param name="sql">Consulta.</param>
    /// <returns>Valor lido.</returns>
    public static async Task<T> EscalarAdminAsync<T>(InstalacaoTestePostgres instalacao, string sql)
    {
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(sql, conexao);
        return (T)(await comando.ExecuteScalarAsync(Token))!;
    }

    /// <summary>
    /// Ordena com comparação ordinal.
    /// </summary>
    /// <param name="itens">Itens.</param>
    /// <returns>Lista ordenada.</returns>
    public static IReadOnlyList<string> Ordenar(IEnumerable<string> itens) => [.. itens.Order(StringComparer.Ordinal)];
}

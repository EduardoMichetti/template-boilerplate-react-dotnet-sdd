namespace Platform.Modules;

/// <summary>
/// Códigos de falha da composição de módulos.
/// </summary>
public static class CodigosComposicaoModulos
{
    /// <summary>Id fora de <c>^[a-z][a-z0-9-]{1,31}$</c>.</summary>
    public const string ModuloIdInvalido = "MODULO_ID_INVALIDO";

    /// <summary>Id da lista de <see cref="ValidadorComposicaoModulos.IdsReservados"/>.</summary>
    public const string ModuloIdReservado = "MODULO_ID_RESERVADO";

    /// <summary>Id repetido.</summary>
    public const string ModuloDuplicado = "MODULO_DUPLICADO";

    /// <summary>Declaração de dados não vazia.</summary>
    public const string ModuloDadosNaoSuportados = "MODULO_DADOS_NAO_SUPORTADOS";

    /// <summary>Permissão sem prefixo <c>&lt;id&gt;.</c> ou fora do formato.</summary>
    public const string PermissaoPrefixoInvalido = "PERMISSAO_PREFIXO_INVALIDO";

    /// <summary>Código repetido no catálogo efetivo.</summary>
    public const string PermissaoDuplicada = "PERMISSAO_DUPLICADA";

    /// <summary>Descrição pt-BR ausente, vazia, longa, com espaços nas pontas ou caractere de controle.</summary>
    public const string PermissaoDescricaoInvalida = "PERMISSAO_DESCRICAO_INVALIDA";

    /// <summary>Id de contrato fora de <c>&lt;id&gt;.&lt;nome&gt;</c> ou versão maior &lt; 1.</summary>
    public const string ContratoInvalido = "CONTRATO_INVALIDO";

    /// <summary>Id de contrato publicado mais de uma vez.</summary>
    public const string ContratoDuplicado = "CONTRATO_DUPLICADO";

    /// <summary>Contrato exigido ausente ou com versão maior diferente.</summary>
    public const string DependenciaNaoAtendida = "DEPENDENCIA_NAO_ATENDIDA";

    /// <summary>Ciclo entre módulos, inclusive auto-dependência.</summary>
    public const string DependenciaCiclica = "DEPENDENCIA_CICLICA";

    /// <summary>Inclusão em perfil que não está declarado em código.</summary>
    public const string PerfilDesconhecido = "PERFIL_DESCONHECIDO";

    /// <summary>Inclusão de permissão que não pertence às declaradas pelo próprio módulo.</summary>
    public const string PerfilPermissaoInvalida = "PERFIL_PERMISSAO_INVALIDA";

    /// <summary>Inclusão no Administrador, que já recebe todo o catálogo efetivo.</summary>
    public const string PerfilAdministradorImplicito = "PERFIL_ADMINISTRADOR_IMPLICITO";
}

/// <summary>
/// Composição de módulos inválida. A mensagem contém só o código e os ids declarados (módulos,
/// permissões, contratos) — nunca descrição, responsabilidade, stack ou configuração.
/// </summary>
public sealed class ExcecaoComposicaoModulos : Exception
{
    /// <summary>
    /// Cria a exceção.
    /// </summary>
    /// <param name="codigo">Código de <see cref="CodigosComposicaoModulos"/>.</param>
    /// <param name="ids">Ids declarados envolvidos.</param>
    public ExcecaoComposicaoModulos(string codigo, params string[] ids)
        : base(ids.Length == 0 ? codigo : $"{codigo}: {string.Join(", ", ids)}")
    {
        Codigo = codigo;
        Ids = ids;
    }

    /// <summary>Código da falha.</summary>
    public string Codigo { get; }

    /// <summary>Ids declarados envolvidos.</summary>
    public IReadOnlyList<string> Ids { get; }
}

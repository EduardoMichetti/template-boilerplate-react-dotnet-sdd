namespace Platform.Application.Access.Operations;

/// <summary>
/// Conta listada por <c>acesso revisar</c>. Única saída do host
/// com email e nome; não vai para o registro no banco nem para stderr. Sem permissões: elas vêm do perfil.
/// </summary>
/// <param name="IdUsuario">Id da conta.</param>
/// <param name="Email">Email da conta.</param>
/// <param name="NomeExibicao">Nome de exibição.</param>
/// <param name="Perfil">Código do perfil gravado.</param>
/// <param name="PerfilConhecido"><c>false</c> quando o perfil não está no catálogo efetivo (conta sem permissões).</param>
/// <param name="Situacao"><c>ativa</c>, <c>bloqueada</c> ou <c>desativada</c>.</param>
/// <param name="Motivo">Motivo da situação, quando houver (valores de <c>--motivo</c>).</param>
/// <param name="ContaSuporte">Conta de suporte do mantenedor.</param>
/// <param name="SenhaProvisoria"><c>nenhuma</c>, <c>pendente</c> ou <c>vencida</c>.</param>
/// <param name="UltimoAcessoEm">Último login, quando registrado.</param>
/// <param name="BloqueadaAte">Fim do bloqueio temporário por tentativas, quando houver.</param>
public sealed record ContaRevisada(
    Guid IdUsuario,
    string Email,
    string NomeExibicao,
    string Perfil,
    bool PerfilConhecido,
    string Situacao,
    string? Motivo,
    bool ContaSuporte,
    string SenhaProvisoria,
    DateTimeOffset? UltimoAcessoEm,
    DateTimeOffset? BloqueadaAte);

namespace Platform.Application.Access.Operations;

using Platform.Application.Access.Operations.Ports;
using Platform.Application.Access.Ports;
using Platform.Domain.Access;

/// <summary>
/// Caso de uso de <c>conta trocar-perfil</c>: perfil do catálogo efetivo; o adaptador encerra as
/// sessões, recusa o mesmo perfil, mantém a conta de suporte como administrador e respeita o último
/// administrador sob a trava. É também o caminho de recuperação: promover um administrador.
/// </summary>
public sealed class CasoUsoTrocarPerfil(
    ExecucaoAcaoContaOperador execucao,
    IManutencaoContas manutencaoContas,
    ICatalogoPerfis catalogoPerfis)
{
    /// <summary>
    /// Executa a troca de perfil.
    /// </summary>
    public Task<ResultadoOperacao> ExecutarAsync(
        Guid idTenant,
        Guid idAmbiente,
        Guid idUsuario,
        string codigoPerfil,
        CancellationToken tokenCancelamento = default) =>
        execucao.ExecutarAsync(
            new AcaoContaOperador(
                idTenant,
                idAmbiente,
                idUsuario,
                TipoOperacaoAcesso.TrocarPerfil,
                (_, _, token) => manutencaoContas.TrocarPerfilAsync(idUsuario, codigoPerfil, token),
                "Falha ao trocar o perfil.",
                Validar: () => catalogoPerfis.Conhece(codigoPerfil) ? null : ResultadoAcaoConta.PerfilDesconhecido(codigoPerfil)),
            tokenCancelamento);
}

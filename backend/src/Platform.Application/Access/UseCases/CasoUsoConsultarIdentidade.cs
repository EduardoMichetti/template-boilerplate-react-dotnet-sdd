namespace Platform.Application.Access.UseCases;

using Microsoft.Extensions.Options;
using Platform.Application.Access.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Domain.Results;
using Platform.Domain.Tenancy;

/// <summary>
/// <c>GET /api/v1/me</c>: somente a própria conta da sessão válida. Instalação inativa → 409.
/// </summary>
/// <param name="instalacao">Configuração da instalação.</param>
/// <param name="consulta">Leitura da conta no banco.</param>
/// <param name="perfis">Catálogo efetivo de perfis (nome do perfil).</param>
/// <param name="operacao">Instante da operação (situação da senha).</param>
public sealed class CasoUsoConsultarIdentidade(
    IOptions<OpcoesInstalacaoTenant> instalacao,
    IConsultaContextoAcesso consulta,
    ICatalogoPerfis perfis,
    IContextoOperacao operacao)
{
    /// <summary>
    /// Lê a identidade corrente.
    /// </summary>
    /// <param name="atual">Sessão autenticada.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Identidade, <c>TENANT_UNAVAILABLE</c> ou <c>AUTH_REQUIRED</c>.</returns>
    public async Task<Resultado<IdentidadeAtual>> ExecutarAsync(SessaoCorrente atual, CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(atual);
        OpcoesInstalacaoTenant config = instalacao.Value;
        if (config.EstadoTenant != EstadoTenant.Ativo)
        {
            return ErrosAcesso.TenantIndisponivel;
        }

        DadosContaAcesso? conta = await consulta.ObterContaAsync(atual.IdUsuario, tokenCancelamento);
        if (conta is null)
        {
            return ErrosAcesso.AutenticacaoNecessaria;
        }

        return IdentidadeAtual.De(conta, config.IdTenant, atual, perfis, operacao.InstanteOperacao);
    }
}

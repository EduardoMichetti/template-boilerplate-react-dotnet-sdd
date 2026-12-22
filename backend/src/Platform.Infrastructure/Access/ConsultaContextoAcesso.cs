namespace Platform.Infrastructure.Access;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Platform.Application.Access.Ports;
using Platform.Infrastructure.Persistence.TenantAccess;

/// <summary>
/// Conta ativa e permissões do seu perfil, lidas a cada chamada, sem claims nem cache: trocar o
/// perfil vale na próxima operação após o commit. As permissões vêm do catálogo de perfis efetivo (fundação e
/// inclusões dos módulos compostos); perfil fora do catálogo resulta em conjunto vazio e aviso no log com o
/// código do perfil, sem dado pessoal.
/// </summary>
/// <param name="contexto">DbContext da requisição.</param>
/// <param name="catalogoPerfis">Catálogo de perfis efetivo da composição.</param>
/// <param name="registrador">Log do aviso de perfil desconhecido.</param>
public sealed partial class ConsultaContextoAcesso(
    AcessoTenantDbContext contexto,
    ICatalogoPerfis catalogoPerfis,
    ILogger<ConsultaContextoAcesso> registrador) : IConsultaContextoAcesso
{
    /// <inheritdoc />
    public async Task<DadosContaAcesso?> ObterContaAsync(Guid idUsuario, CancellationToken tokenCancelamento)
    {
        var conta = await contexto.Users
            .AsNoTracking()
            .Where(u => u.Id == idUsuario && u.EstaAtivo)
            .Select(u => new { u.Id, u.Email, u.NomeExibicao, u.CodigoPerfil, u.PreferenciaTema, u.SenhaProvisoriaAte })
            .FirstOrDefaultAsync(tokenCancelamento);

        if (conta is null || string.IsNullOrEmpty(conta.Email))
        {
            return null;
        }

        if (!catalogoPerfis.Conhece(conta.CodigoPerfil))
        {
            RegistrarPerfilDesconhecido(registrador, conta.CodigoPerfil);
        }

        List<string> permissoes = [.. catalogoPerfis.PermissoesDo(conta.CodigoPerfil).Order(StringComparer.Ordinal)];
        return new DadosContaAcesso(conta.Id, conta.Email, conta.NomeExibicao, permissoes, conta.CodigoPerfil, conta.PreferenciaTema, conta.SenhaProvisoriaAte);
    }

    [LoggerMessage(EventId = 1004, EventName = "PerfilDesconhecido", Level = LogLevel.Warning,
        Message = "Conta com perfil fora do catálogo efetivo; nenhuma permissão. Perfil: {CodigoPerfil}")]
    private static partial void RegistrarPerfilDesconhecido(ILogger registrador, string codigoPerfil);
}

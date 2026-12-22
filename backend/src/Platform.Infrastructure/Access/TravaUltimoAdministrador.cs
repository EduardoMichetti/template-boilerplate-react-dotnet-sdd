namespace Platform.Infrastructure.Access;

using Microsoft.EntityFrameworkCore;
using Platform.Application.Access.Ports;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;

/// <summary>
/// Trava do último administrador: <c>pg_advisory_xact_lock</c> com chave fixa da fundação,
/// tomado dentro da transação da ação antes de ler a conta-alvo; a contagem dos administradores ativos vem
/// depois do lock, então duas ações simultâneas sobre os dois últimos administradores se serializam. Só as
/// ações que podem reduzir administradores ativos (trocar perfil, bloquear, desativar) pegam a trava.
/// Administrador ativo = conta ativa, sem bloqueio administrativo, com perfil que contém todo o catálogo
/// (o bloqueio temporário por tentativas não tira a condição).
/// </summary>
/// <param name="contexto">DbContext da transação da ação.</param>
/// <param name="catalogoPerfis">Catálogo de perfis efetivo.</param>
public sealed class TravaUltimoAdministrador(AcessoTenantDbContext contexto, ICatalogoPerfis catalogoPerfis)
{
    /// <summary>
    /// Chave do advisory lock, fixa da fundação; nenhum módulo usa advisory lock com ela.
    /// </summary>
    public const long ChaveFundacao = 0x4C35_4144_4D49_4E00;

    /// <summary>
    /// Toma o lock até o fim da transação corrente (exige transação aberta no <paramref name="contexto"/>).
    /// </summary>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Tarefa concluída quando o lock é obtido.</returns>
    /// <exception cref="InvalidOperationException">Sem transação aberta: o lock seria solto na hora.</exception>
    public async Task TravarAsync(CancellationToken tokenCancelamento)
    {
        if (contexto.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A trava do último administrador exige a transação da ação.");
        }

        _ = await contexto.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ChaveFundacao})", tokenCancelamento);
    }

    /// <summary>
    /// Indica se a conta é administrador ativo.
    /// </summary>
    /// <param name="usuario">Conta.</param>
    /// <returns><c>true</c> quando ativa, sem bloqueio administrativo e com perfil de administrador pleno.</returns>
    public bool EhAdministradorAtivo(UsuarioAplicacao usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        return usuario.EstaAtivo && usuario.BloqueadaEm is null && catalogoPerfis.EhAdministradorPleno(usuario.CodigoPerfil);
    }

    /// <summary>
    /// Conta os administradores ativos (chamar depois de <see cref="TravarAsync"/>).
    /// </summary>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Quantidade de administradores ativos.</returns>
    public Task<int> ContarAdministradoresAtivosAsync(CancellationToken tokenCancelamento)
    {
        List<string> perfisAdministrador = [.. catalogoPerfis.Perfis
            .Select(p => p.Codigo)
            .Where(catalogoPerfis.EhAdministradorPleno)];
        return contexto.Users.CountAsync(
            u => u.EstaAtivo && u.BloqueadaEm == null && perfisAdministrador.Contains(u.CodigoPerfil),
            tokenCancelamento);
    }

    /// <summary>
    /// Indica se tirar a condição de administrador ativo da conta deixaria a empresa sem nenhum (lock já tomado).
    /// </summary>
    /// <param name="usuario">Conta-alvo, lida depois do lock.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns><c>true</c> quando a conta é o último administrador ativo.</returns>
    public async Task<bool> EhUltimoAdministradorAsync(UsuarioAplicacao usuario, CancellationToken tokenCancelamento) =>
        EhAdministradorAtivo(usuario) && await ContarAdministradoresAtivosAsync(tokenCancelamento) <= 1;
}

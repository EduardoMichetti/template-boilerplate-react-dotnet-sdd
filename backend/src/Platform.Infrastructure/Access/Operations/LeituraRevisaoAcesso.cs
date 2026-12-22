namespace Platform.Infrastructure.Access.Operations;

using Microsoft.EntityFrameworkCore;
using Platform.Application.Access.Operations.Ports;
using Platform.Infrastructure.Persistence.TenantAccess;

/// <summary>
/// Leituras de <c>acesso revisar</c>, sem rastreamento e sem alterar nada: existência de sessão
/// vigente não revogada e a lista de contas com o estado atual (perfil, situação, suporte, senha provisória).
/// </summary>
public sealed class LeituraRevisaoAcesso(AcessoTenantDbContext contexto) : ILeituraRevisaoAcesso
{
    /// <inheritdoc />
    /// <remarks>
    /// Expiração efetiva = <c>LEAST(UltimoUsoEm + JanelaInatividadeMinutos, TetoAbsolutoEm)</c>,
    /// calculada no SQL com <paramref name="instante"/> como parâmetro (sem relógio do banco).
    /// </remarks>
    public Task<bool> ExisteSessaoVigenteNaoRevogadaAsync(DateTimeOffset instante, CancellationToken tokenCancelamento = default) =>
        contexto.Sessoes
            .AsNoTracking()
            .AnyAsync(
                s => s.RevogadaEm == null
                     && s.TetoAbsolutoEm > instante
                     && EF.Functions.Least(s.UltimoUsoEm.AddMinutes(s.JanelaInatividadeMinutos), s.TetoAbsolutoEm) > instante,
                tokenCancelamento);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContaLidaRevisao>> ListarContasAsync(CancellationToken tokenCancelamento = default) =>
        await contexto.Users
            .AsNoTracking()
            .Select(u => new ContaLidaRevisao(
                u.Id,
                u.Email ?? string.Empty,
                u.NomeExibicao,
                u.CodigoPerfil,
                u.ContaSuporte,
                u.SenhaProvisoriaAte,
                u.UltimoAcessoEm,
                u.BloqueadaEm,
                u.MotivoBloqueio,
                u.DesativadaEm,
                u.MotivoDesativacao,
                u.LockoutEnd))
            .ToListAsync(tokenCancelamento);
}

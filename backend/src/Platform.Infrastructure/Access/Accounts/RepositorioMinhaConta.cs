namespace Platform.Infrastructure.Access.Accounts;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Platform.Application;
using Platform.Application.Access;
using Platform.Application.Access.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Domain.Access;
using Platform.Domain.Identifiers;
using Platform.Domain.Results;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;

/// <summary>
/// Adaptador de <see cref="IRepositorioMinhaConta"/> sobre o Identity e o <see cref="AcessoTenantDbContext"/> da
/// requisição. Conflito de concorrência na troca da senha recarrega e repete até
/// <see cref="IRepositorioSessoes.MaximoTentativasRevogacao"/> vezes; esgotado ou falha ao gravar → 503.
/// </summary>
/// <param name="gerenciador">Gerenciador de contas.</param>
/// <param name="contexto">Banco do tenant.</param>
/// <param name="sessoes">Revogação e emissão de sessões na mesma transação.</param>
/// <param name="operacao">Instante e id da operação.</param>
/// <param name="instalacao">Tenant e ambiente da instalação.</param>
public sealed class RepositorioMinhaConta(
    GerenciadorUsuariosAplicacao gerenciador,
    AcessoTenantDbContext contexto,
    IRepositorioSessoes sessoes,
    IContextoOperacao operacao,
    IOptions<OpcoesInstalacaoTenant> instalacao) : IRepositorioMinhaConta
{
    private const string CodigoConflitoIdentity = nameof(IdentityErrorDescriber.ConcurrencyFailure);

    /// <inheritdoc />
    public async Task<Resultado<SessaoEmitida>> TrocarSenhaAsync(TrocaPropriaSenha troca, CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(troca);
        for (int tentativa = 1; ; tentativa++)
        {
            await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync(tokenCancelamento);
            try
            {
                Resultado<SessaoEmitida>? resultado = await TentarTrocarAsync(troca, transacao, tokenCancelamento);
                if (resultado is not null)
                {
                    return resultado;
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                await DesfazerAsync(transacao);
            }
            catch (DbUpdateException ex)
            {
                await DesfazerAsync(transacao);
                throw new ExcecaoDependenciaIndisponivel("Falha ao gravar a troca da própria senha.", ex);
            }

            contexto.ChangeTracker.Clear();
            if (tentativa >= IRepositorioSessoes.MaximoTentativasRevogacao)
            {
                throw new ExcecaoDependenciaIndisponivel("Troca da própria senha esgotou as tentativas por conflito de concorrência.");
            }
        }
    }

    /// <inheritdoc />
    public async Task<Resultado> CorrigirNomeAsync(Guid idUsuario, string nomeExibicao, CancellationToken tokenCancelamento)
    {
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync(tokenCancelamento);
        try
        {
            UsuarioAplicacao? usuario = await contexto.Users.FirstOrDefaultAsync(u => u.Id == idUsuario && u.EstaAtivo, tokenCancelamento);
            if (usuario is null)
            {
                await DesfazerAsync(transacao);
                return ErrosAcesso.AutenticacaoNecessaria;
            }

            if (string.Equals(usuario.NomeExibicao, nomeExibicao, StringComparison.Ordinal))
            {
                await DesfazerAsync(transacao);
                return Resultado.Ok();
            }

            string nomeAnterior = usuario.NomeExibicao;
            usuario.NomeExibicao = nomeExibicao;
            usuario.ConcurrencyStamp = IdentificadorV7.Gerar(operacao.InstanteOperacao).ToString();
            usuario.Validar();
            RegistroOperacaoAcesso registro = Registro(TipoOperacaoAcesso.CorrigirProprioNome, idUsuario);
            registro.NomeAnterior = nomeAnterior;
            registro.NomeNovo = nomeExibicao;
            registro.Validar();
            contexto.OperacoesAcesso.Add(registro);
            await contexto.SaveChangesAsync(tokenCancelamento);
            await transacao.CommitAsync(tokenCancelamento);
            return Resultado.Ok();
        }
        catch (DbUpdateConcurrencyException)
        {
            await DesfazerAsync(transacao);
            return ErrosConta.AlteracaoConcorrente;
        }
        catch (DbUpdateException ex)
        {
            await DesfazerAsync(transacao);
            throw new ExcecaoDependenciaIndisponivel("Falha ao gravar a correção do próprio nome.", ex);
        }
    }

    /// <inheritdoc />
    public async Task<Resultado> GravarTemaAsync(Guid idUsuario, PreferenciaTema tema, CancellationToken tokenCancelamento)
    {
        try
        {
            UsuarioAplicacao? usuario = await contexto.Users.FirstOrDefaultAsync(u => u.Id == idUsuario && u.EstaAtivo, tokenCancelamento);
            if (usuario is null)
            {
                return ErrosAcesso.AutenticacaoNecessaria;
            }

            if (usuario.PreferenciaTema == tema)
            {
                return Resultado.Ok();
            }

            usuario.PreferenciaTema = tema;
            usuario.ConcurrencyStamp = IdentificadorV7.Gerar(operacao.InstanteOperacao).ToString();
            await contexto.SaveChangesAsync(tokenCancelamento);
            return Resultado.Ok();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ErrosConta.AlteracaoConcorrente;
        }
        catch (DbUpdateException ex)
        {
            throw new ExcecaoDependenciaIndisponivel("Falha ao gravar a preferência de tema.", ex);
        }
    }

    /// <summary>
    /// Uma tentativa da troca; <c>null</c> pede repetição (conflito já desfeito).
    /// </summary>
    private async Task<Resultado<SessaoEmitida>?> TentarTrocarAsync(
        TrocaPropriaSenha troca,
        IDbContextTransaction transacao,
        CancellationToken tokenCancelamento)
    {
        Guid idUsuario = troca.Atual.IdUsuario;
        UsuarioAplicacao? usuario = await contexto.Users.FirstOrDefaultAsync(u => u.Id == idUsuario && u.EstaAtivo, tokenCancelamento);
        if (usuario is null)
        {
            await DesfazerAsync(transacao);
            return ErrosAcesso.AutenticacaoNecessaria;
        }

        if (RegrasSenhaProvisoria.Situacao(usuario.SenhaProvisoriaAte, operacao.InstanteOperacao) == SituacaoSenha.ProvisoriaVencida)
        {
            await DesfazerAsync(transacao);
            return ErrosConta.SenhaProvisoriaVencida;
        }

        if (!await gerenciador.CheckPasswordAsync(usuario, troca.SenhaAtual))
        {
            bool contada = await RegistrarFalhaAsync(usuario, transacao, tokenCancelamento);
            return contada ? (Resultado<SessaoEmitida>)ErrosConta.SenhaAtualIncorreta : null;
        }

        if (string.Equals(troca.SenhaAtual, troca.NovaSenha, StringComparison.Ordinal))
        {
            await DesfazerAsync(transacao);
            return ErrosConta.SenhaIgualAtual;
        }

        usuario.PasswordHash = gerenciador.PasswordHasher.HashPassword(usuario, troca.NovaSenha);
        usuario.SenhaProvisoriaAte = null;
        usuario.PrimeiroAcessoConcluido = true;
        usuario.AccessFailedCount = 0;
        usuario.LockoutEnd = null;
        IdentityResult carimbo = await gerenciador.UpdateSecurityStampAsync(usuario);
        if (!carimbo.Succeeded)
        {
            await DesfazerAsync(transacao);
            return EhConflito(carimbo) ? null : throw new ExcecaoDependenciaIndisponivel("Falha ao gravar a senha nova.");
        }

        await sessoes.RevogarTodasDaContaAsync(idUsuario, tokenCancelamento);
        SessaoPendente pendente = troca.NovaSessao;
        SessaoEmitida emitida = await sessoes.AdicionarNaTransacaoAsync(
            new NovaSessao(
                pendente.IdSessao,
                idUsuario,
                pendente.EpocaAcesso,
                pendente.TetoAbsolutoEm,
                pendente.JanelaInatividadeMinutos,
                pendente.ProtegerTicket(usuario.SecurityStamp!)),
            tokenCancelamento);

        RegistroOperacaoAcesso registro = Registro(TipoOperacaoAcesso.TrocarPropriaSenha, idUsuario);
        registro.Validar();
        contexto.OperacoesAcesso.Add(registro);
        await contexto.SaveChangesAsync(tokenCancelamento);
        await transacao.CommitAsync(tokenCancelamento);
        return emitida;
    }

    /// <summary>
    /// Conta a falha da senha atual (regra da 001): se confirmar o bloqueio temporário, revoga todas as sessões,
    /// inclusive a atual, e troca o carimbo. <c>false</c> quando houve conflito (já desfeito).
    /// </summary>
    private async Task<bool> RegistrarFalhaAsync(UsuarioAplicacao usuario, IDbContextTransaction transacao, CancellationToken tokenCancelamento)
    {
        IdentityResult falha = await gerenciador.AccessFailedAsync(usuario);
        if (!falha.Succeeded)
        {
            await DesfazerAsync(transacao);
            return EhConflito(falha) ? false : throw new ExcecaoDependenciaIndisponivel("Falha ao registrar tentativa.");
        }

        if (await gerenciador.IsLockedOutAsync(usuario))
        {
            await sessoes.RevogarTodasDaContaAsync(usuario.Id, tokenCancelamento);
            IdentityResult carimbo = await gerenciador.UpdateSecurityStampAsync(usuario);
            if (!carimbo.Succeeded)
            {
                await DesfazerAsync(transacao);
                return EhConflito(carimbo) ? false : throw new ExcecaoDependenciaIndisponivel("Falha ao confirmar o bloqueio.");
            }
        }

        await transacao.CommitAsync(tokenCancelamento);
        return true;
    }

    private RegistroOperacaoAcesso Registro(TipoOperacaoAcesso tipo, Guid idUsuario) =>
        new()
        {
            IdOperacao = operacao.IdOperacao,
            IdTenant = instalacao.Value.IdTenant,
            IdAmbiente = instalacao.Value.IdAmbiente,
            IdUsuarioAlvo = idUsuario,
            IdUsuarioAutor = idUsuario,
            LoginOperador = null,
            PapelExecutor = PapelExecutorOperacao.Usuario,
            TipoOperacao = tipo,
            RegistradaEm = operacao.InstanteOperacao,
            Resultado = ResultadoOperacaoAcesso.Sucesso,
            CodigoResultado = "SUCESSO",
        };

    private static async Task DesfazerAsync(IDbContextTransaction transacao)
    {
        if (transacao.GetDbTransaction().Connection is not null)
        {
            await transacao.RollbackAsync(CancellationToken.None);
        }
    }

    private static bool EhConflito(IdentityResult resultado) =>
        resultado.Errors.Any(e => string.Equals(e.Code, CodigoConflitoIdentity, StringComparison.Ordinal));
}

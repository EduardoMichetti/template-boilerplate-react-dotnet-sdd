namespace Platform.Infrastructure.Access.Accounts;

using System.Data;
using System.Linq.Expressions;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Npgsql;
using Platform.Application;
using Platform.Application.Access;
using Platform.Application.Access.Accounts;
using Platform.Application.Access.Ports;
using Platform.Application.Auditing;
using Platform.Application.Configuration;
using Platform.Domain.Access;
using Platform.Domain.Identifiers;
using Platform.Domain.Results;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;

/// <summary>
/// Adaptador de <see cref="IRepositorioContas"/> sobre o Identity e o <see cref="AcessoTenantDbContext"/> da
/// requisição. As mudanças vão direto na entidade, com <c>ConcurrencyStamp</c> novo conferido
/// pelo EF; a criação passa pelo <see cref="UserManager{TUser}"/> (validação de duplicidade e normalização).
/// </summary>
/// <param name="gerenciador">Gerenciador de contas.</param>
/// <param name="contexto">Banco do tenant.</param>
/// <param name="sessoes">Revogação das sessões na mesma transação.</param>
/// <param name="trava">Trava e contagem do último administrador.</param>
/// <param name="perfis">Catálogo efetivo de perfis.</param>
/// <param name="operacao">Instante e id da operação.</param>
/// <param name="instalacao">Tenant e ambiente da instalação.</param>
public sealed class RepositorioContas(
    GerenciadorUsuariosAplicacao gerenciador,
    AcessoTenantDbContext contexto,
    IRepositorioSessoes sessoes,
    TravaUltimoAdministrador trava,
    ICatalogoPerfis perfis,
    IContextoOperacao operacao,
    IOptions<OpcoesInstalacaoTenant> instalacao) : IRepositorioContas
{
    private const char Escape = '\\';
    private const string ViolacaoUnicidade = PostgresErrorCodes.UniqueViolation;

    private static readonly Expression<Func<UsuarioAplicacao, DadosConta>> Projecao = u => new DadosConta(
        u.Id,
        u.NomeExibicao,
        u.Email!,
        u.CodigoPerfil,
        u.ContaSuporte,
        u.PrimeiroAcessoConcluido,
        u.SenhaProvisoriaAte,
        u.UltimoAcessoEm,
        u.BloqueadaEm,
        u.MotivoBloqueio,
        u.DesativadaEm,
        u.MotivoDesativacao,
        u.LockoutEnd,
        u.CriadoEm,
        u.AlteradoEm);

    private static readonly Func<UsuarioAplicacao, DadosConta> ProjecaoCompilada = Projecao.Compile();

    /// <inheritdoc />
    public async Task<PaginaDadosContas> ListarAsync(FiltroContas filtro, DateTimeOffset agora, CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        IQueryable<UsuarioAplicacao> consulta = Filtrar(contexto.Users.AsNoTracking(), filtro, agora);
        IOrderedQueryable<UsuarioAplicacao> ordenada = filtro.Ordem == OrdemContas.UltimoAcesso
            ? consulta.OrderBy(u => u.UltimoAcessoEm != null).ThenBy(u => u.UltimoAcessoEm).ThenBy(u => u.Id)
            : consulta.OrderBy(u => u.NomeExibicao).ThenBy(u => u.Id);

        // Contagem e página na mesma fotografia.
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, tokenCancelamento);
        int total = await consulta.CountAsync(tokenCancelamento);
        List<DadosConta> itens = total == 0
            ? []
            : await ordenada
                .Skip((filtro.Pagina - 1) * filtro.TamanhoPagina)
                .Take(filtro.TamanhoPagina)
                .Select(Projecao)
                .ToListAsync(tokenCancelamento);
        await transacao.CommitAsync(tokenCancelamento);
        return new PaginaDadosContas(itens, total);
    }

    /// <inheritdoc />
    public Task<DadosConta?> ConsultarAsync(Guid idUsuario, CancellationToken tokenCancelamento) =>
        contexto.Users.AsNoTracking().Where(u => u.Id == idUsuario).Select(Projecao).FirstOrDefaultAsync(tokenCancelamento);

    /// <inheritdoc />
    public async Task<Resultado<DadosConta>> CriarAsync(NovaConta nova, CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(nova);
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync(tokenCancelamento);
        try
        {
            UsuarioAplicacao usuario = new()
            {
                Id = nova.IdUsuario,
                UserName = nova.Email,
                Email = nova.Email,
                NomeExibicao = nova.NomeExibicao,
                FkIdTenant = instalacao.Value.IdTenant,
                CodigoPerfil = nova.CodigoPerfil,
                ContaSuporte = false,
                PrimeiroAcessoConcluido = false,
                SenhaProvisoriaAte = nova.SenhaProvisoriaAte,
                LockoutEnabled = true,
            };
            usuario.Validar();
            IdentityResult resultado = await gerenciador.CreateAsync(usuario, nova.Senha);
            if (!resultado.Succeeded)
            {
                await DesfazerAsync(transacao);
                return resultado.Errors.Any(e => e.Code.Contains("Duplicate", StringComparison.Ordinal))
                    ? ErrosConta.EmailJaCadastrado
                    : throw new InvalidOperationException(
                        $"Identity recusou a conta nova validada: {string.Join(',', resultado.Errors.Select(e => e.Code))}.");
            }

            RegistroOperacaoAcesso registro = Registro(TipoOperacaoAcesso.CriarConta, nova.IdUsuario, nova.IdAutor);
            registro.CodigoPerfilNovo = nova.CodigoPerfil;
            registro.Validar();
            contexto.OperacoesAcesso.Add(registro);
            await contexto.SaveChangesAsync(tokenCancelamento);
            await transacao.CommitAsync(tokenCancelamento);
            return ProjecaoCompilada(usuario);
        }
        catch (DbUpdateException ex) when (EhViolacaoUnicidade(ex))
        {
            await DesfazerAsync(transacao);
            return ErrosConta.EmailJaCadastrado;
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            await DesfazerAsync(transacao);
            throw new ExcecaoDependenciaIndisponivel("Falha ao gravar a conta nova.", ex);
        }
    }

    /// <inheritdoc />
    public async Task<Resultado<DadosConta>> ExecutarAsync(ComandoConta comando, Func<DadosConta, Erro?> regras, CancellationToken tokenCancelamento)
    {
        ArgumentNullException.ThrowIfNull(comando);
        ArgumentNullException.ThrowIfNull(regras);
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync(tokenCancelamento);
        try
        {
            if (PodeReduzirAdministradores(comando.Acao))
            {
                await trava.TravarAsync(tokenCancelamento);
            }

            UsuarioAplicacao? usuario = await contexto.Users.FirstOrDefaultAsync(u => u.Id == comando.IdAlvo, tokenCancelamento);
            Erro? recusa = usuario is null
                ? ErrosConta.NaoEncontrada
                : regras(ProjecaoCompilada(usuario)) ?? await VerificarGravacaoAsync(comando, usuario, tokenCancelamento);
            if (recusa is not null)
            {
                await DesfazerAsync(transacao);
                return recusa;
            }

            if (EncerraSessoes(comando.Acao))
            {
                await sessoes.RevogarTodasDaContaAsync(comando.IdAlvo, tokenCancelamento);
            }

            RegistroOperacaoAcesso? registro = Aplicar(comando, usuario!);
            if (registro is null)
            {
                await DesfazerAsync(transacao);
                return ProjecaoCompilada(usuario!);
            }

            usuario!.ConcurrencyStamp = IdentificadorV7.Gerar(operacao.InstanteOperacao).ToString();
            usuario.Validar();
            registro.Validar();
            contexto.OperacoesAcesso.Add(registro);
            await contexto.SaveChangesAsync(tokenCancelamento);
            await transacao.CommitAsync(tokenCancelamento);
            return ProjecaoCompilada(usuario);
        }
        catch (DbUpdateConcurrencyException)
        {
            await DesfazerAsync(transacao);
            return ErrosConta.AlteracaoConcorrente;
        }
        catch (DbUpdateException ex) when (EhViolacaoUnicidade(ex))
        {
            await DesfazerAsync(transacao);
            return ErrosConta.EmailJaCadastrado;
        }
        catch (DbUpdateException ex)
        {
            await DesfazerAsync(transacao);
            throw new ExcecaoDependenciaIndisponivel("Falha ao gravar a ação sobre a conta.", ex);
        }
    }

    private static IQueryable<UsuarioAplicacao> Filtrar(IQueryable<UsuarioAplicacao> consulta, FiltroContas filtro, DateTimeOffset agora)
    {
        if (filtro.Busca is { Length: > 0 } busca)
        {
            string padrao = $"%{EscaparCuringas(busca)}%";
            string padraoEmail = padrao.ToUpperInvariant();
            consulta = consulta.Where(u =>
                EF.Functions.ILike(u.NomeExibicao, padrao, Escape.ToString())
                || EF.Functions.ILike(u.NormalizedEmail!, padraoEmail, Escape.ToString()));
        }

        consulta = filtro.Situacao switch
        {
            SituacaoConta.Desativada => consulta.Where(u => u.DesativadaEm != null),
            SituacaoConta.Bloqueada => consulta.Where(u => u.DesativadaEm == null && (u.BloqueadaEm != null || u.LockoutEnd > agora)),
            SituacaoConta.Ativa => consulta.Where(u => u.DesativadaEm == null && u.BloqueadaEm == null && (u.LockoutEnd == null || u.LockoutEnd <= agora)),
            _ => consulta,
        };

        if (filtro.CodigoPerfil is { } perfil)
        {
            consulta = consulta.Where(u => u.CodigoPerfil == perfil);
        }

        if (filtro.UltimoAcesso is { } ultimoAcesso)
        {
            consulta = ultimoAcesso == FiltroUltimoAcesso.Nunca
                ? consulta.Where(u => u.UltimoAcessoEm == null && !u.PrimeiroAcessoConcluido)
                : WhereAntesDe(consulta, EstadoConta.LimiteSemAcesso(ultimoAcesso, agora));
        }

        return consulta;
    }

    private static IQueryable<UsuarioAplicacao> WhereAntesDe(IQueryable<UsuarioAplicacao> consulta, DateTimeOffset limite) =>
        consulta.Where(u => u.UltimoAcessoEm != null && u.UltimoAcessoEm < limite);

    /// <summary>
    /// Escapa <c>\</c>, <c>%</c> e <c>_</c> para o <c>ILIKE</c>: a busca é sempre por trecho literal.
    /// </summary>
    private static string EscaparCuringas(string valor) =>
        valor.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private static bool PodeReduzirAdministradores(AcaoConta acao) =>
        acao is AcaoConta.TrocarPerfil or AcaoConta.Bloquear or AcaoConta.Desativar;

    private static bool EncerraSessoes(AcaoConta acao) =>
        acao is AcaoConta.TrocarPerfil or AcaoConta.Bloquear or AcaoConta.Desativar or AcaoConta.RedefinirSenha or AcaoConta.EncerrarSessoes;

    private static bool EhViolacaoUnicidade(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: ViolacaoUnicidade };

    private static string NovoCarimboSeguranca() => Convert.ToHexString(RandomNumberGenerator.GetBytes(20));

    private static async Task DesfazerAsync(IDbContextTransaction transacao)
    {
        if (transacao.GetDbTransaction().Connection is not null)
        {
            await transacao.RollbackAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Regras que dependem do banco, depois das regras da ação: último administrador (sob a trava) e e-mail em uso.
    /// </summary>
    private async Task<Erro?> VerificarGravacaoAsync(ComandoConta comando, UsuarioAplicacao usuario, CancellationToken tokenCancelamento)
    {
        bool reduz = comando.Acao switch
        {
            AcaoConta.TrocarPerfil => !perfis.EhAdministradorPleno(comando.CodigoPerfil),
            AcaoConta.Bloquear or AcaoConta.Desativar => true,
            _ => false,
        };
        if (reduz && await trava.EhUltimoAdministradorAsync(usuario, tokenCancelamento))
        {
            return ErrosConta.UltimoAdministrador;
        }

        if (comando.Acao == AcaoConta.CorrigirDados && comando.Email is { } email
            && !string.Equals(email, usuario.Email, StringComparison.Ordinal))
        {
            string normalizado = gerenciador.NormalizeEmail(email);
            bool emUso = await contexto.Users.AnyAsync(
                u => u.Id != usuario.Id && (u.NormalizedEmail == normalizado || u.NormalizedUserName == normalizado),
                tokenCancelamento);
            return emUso ? ErrosConta.EmailJaCadastrado : null;
        }

        return null;
    }

    /// <summary>
    /// Aplica a ação na entidade e monta o registro; <c>null</c> quando a correção não muda nada.
    /// </summary>
    private RegistroOperacaoAcesso? Aplicar(ComandoConta comando, UsuarioAplicacao usuario)
    {
        DateTimeOffset agora = operacao.InstanteOperacao;
        RegistroOperacaoAcesso registro;
        switch (comando.Acao)
        {
            case AcaoConta.CorrigirDados:
                return Corrigir(comando, usuario);
            case AcaoConta.TrocarPerfil:
                registro = Registro(TipoOperacaoAcesso.TrocarPerfil, usuario.Id, comando.IdAutor);
                registro.CodigoPerfilAnterior = usuario.CodigoPerfil;
                registro.CodigoPerfilNovo = comando.CodigoPerfil;
                usuario.CodigoPerfil = comando.CodigoPerfil!;
                break;
            case AcaoConta.Bloquear:
                registro = Registro(TipoOperacaoAcesso.BloquearConta, usuario.Id, comando.IdAutor);
                registro.MotivoSituacao = comando.Motivo;
                usuario.Bloquear(agora, comando.Motivo!.Value);
                break;
            case AcaoConta.Desbloquear:
                registro = Registro(TipoOperacaoAcesso.DesbloquearConta, usuario.Id, comando.IdAutor);
                usuario.Desbloquear();
                usuario.LockoutEnd = null;
                usuario.AccessFailedCount = 0;
                return registro;
            case AcaoConta.Desativar:
                registro = Registro(TipoOperacaoAcesso.DesativarConta, usuario.Id, comando.IdAutor);
                registro.MotivoSituacao = comando.Motivo;
                usuario.Desativar(agora, comando.Motivo);
                break;
            case AcaoConta.Reativar:
                registro = Registro(TipoOperacaoAcesso.ReativarConta, usuario.Id, comando.IdAutor);
                usuario.Reativar();
                DefinirSenhaProvisoria(comando, usuario);
                break;
            case AcaoConta.RedefinirSenha:
                registro = Registro(TipoOperacaoAcesso.RedefinirSenha, usuario.Id, comando.IdAutor);
                DefinirSenhaProvisoria(comando, usuario);
                usuario.AccessFailedCount = 0;
                usuario.LockoutEnd = null;
                break;
            case AcaoConta.EncerrarSessoes:
                registro = Registro(TipoOperacaoAcesso.RevogarSessoes, usuario.Id, comando.IdAutor);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(comando), comando.Acao, "Ação de conta desconhecida.");
        }

        // Toda ação que chega aqui encerra as sessões ou troca a senha: carimbo de segurança novo.
        usuario.SecurityStamp = NovoCarimboSeguranca();
        return registro;
    }

    private RegistroOperacaoAcesso? Corrigir(ComandoConta comando, UsuarioAplicacao usuario)
    {
        RegistroOperacaoAcesso registro = Registro(TipoOperacaoAcesso.CorrigirDadosConta, usuario.Id, comando.IdAutor);
        bool mudou = false;
        if (comando.NomeExibicao is { } nome && !string.Equals(nome, usuario.NomeExibicao, StringComparison.Ordinal))
        {
            registro.NomeAnterior = usuario.NomeExibicao;
            registro.NomeNovo = nome;
            usuario.NomeExibicao = nome;
            mudou = true;
        }

        if (comando.Email is { } email && !string.Equals(email, usuario.Email, StringComparison.Ordinal))
        {
            registro.EmailAnterior = usuario.Email;
            registro.EmailNovo = email;
            usuario.Email = email;
            usuario.NormalizedEmail = gerenciador.NormalizeEmail(email);
            usuario.UserName = email;
            usuario.NormalizedUserName = gerenciador.NormalizeName(email);
            usuario.SecurityStamp = NovoCarimboSeguranca();
            mudou = true;
        }

        return mudou ? registro : null;
    }

    private void DefinirSenhaProvisoria(ComandoConta comando, UsuarioAplicacao usuario)
    {
        usuario.PasswordHash = gerenciador.PasswordHasher.HashPassword(usuario, comando.Senha!);
        usuario.SenhaProvisoriaAte = comando.SenhaProvisoriaAte;
    }

    private RegistroOperacaoAcesso Registro(TipoOperacaoAcesso tipo, Guid idAlvo, Guid idAutor) =>
        new()
        {
            IdOperacao = operacao.IdOperacao,
            IdTenant = instalacao.Value.IdTenant,
            IdAmbiente = instalacao.Value.IdAmbiente,
            IdUsuarioAlvo = idAlvo,
            IdUsuarioAutor = idAutor,
            LoginOperador = null,
            PapelExecutor = PapelExecutorOperacao.Usuario,
            TipoOperacao = tipo,
            RegistradaEm = operacao.InstanteOperacao,
            Resultado = ResultadoOperacaoAcesso.Sucesso,
            CodigoResultado = "SUCESSO",
        };
}

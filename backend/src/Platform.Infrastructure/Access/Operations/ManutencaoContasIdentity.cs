namespace Platform.Infrastructure.Access.Operations;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Platform.Application.Access.Operations.Ports;
using Platform.Application.Access.Ports;
using Platform.Application.Configuration;
using Platform.Domain.Access;
using Platform.Infrastructure.Access;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;

/// <summary>
/// Manutenção de contas da CLI baseada no ASP.NET Core Identity (<see cref="GerenciadorUsuariosAplicacao"/>), dentro
/// da transação aberta pelo caso de uso. As ações que podem reduzir administradores ativos pegam
/// <see cref="TravaUltimoAdministrador"/> antes de ler a conta.
/// </summary>
public sealed class ManutencaoContasIdentity(
    GerenciadorUsuariosAplicacao gerenciador,
    IRepositorioSessoes repositorioSessoes,
    TravaUltimoAdministrador travaUltimoAdministrador,
    ICatalogoPerfis catalogoPerfis,
    IOptions<OpcoesInstalacaoTenant> instalacao) : IManutencaoContas
{
    /// <inheritdoc />
    public async Task<ResultadoAcaoConta> CriarContaAsync(NovaContaOperador dados, string senha, CancellationToken tokenCancelamento = default)
    {
        ArgumentNullException.ThrowIfNull(dados);
        UsuarioAplicacao usuario = new()
        {
            Id = dados.IdUsuario,
            UserName = dados.Email,
            Email = dados.Email,
            NomeExibicao = dados.NomeExibicao,
            FkIdTenant = instalacao.Value.IdTenant,
            CodigoPerfil = dados.CodigoPerfil,
            ContaSuporte = dados.ContaSuporte,
            PrimeiroAcessoConcluido = false,
            SenhaProvisoriaAte = dados.SenhaProvisoriaAte,
            LockoutEnabled = true,
        };

        IdentityResult resultado = await gerenciador.CreateAsync(usuario, senha);
        if (resultado.Succeeded)
        {
            return ResultadoAcaoConta.Ok(new DetalheRegistroConta(CodigoPerfilNovo: dados.CodigoPerfil));
        }

        IdentityError? erroSenha = resultado.Errors.FirstOrDefault(e =>
            e.Code.StartsWith("Password", StringComparison.OrdinalIgnoreCase));
        if (erroSenha is not null)
        {
            return ResultadoAcaoConta.SenhaForaDaPolitica(erroSenha.Description);
        }

        IdentityError? erroDuplicado = resultado.Errors.FirstOrDefault(e =>
            e.Code.Contains("Duplicate", StringComparison.OrdinalIgnoreCase));
        if (erroDuplicado is not null)
        {
            return ResultadoAcaoConta.EmailJaCadastrado();
        }

        IdentityError? erroEmail = resultado.Errors.FirstOrDefault(e =>
            e.Code is nameof(IdentityErrorDescriber.InvalidEmail) or nameof(IdentityErrorDescriber.InvalidUserName));
        if (erroEmail is not null)
        {
            return ResultadoAcaoConta.EmailInvalido(erroEmail.Description);
        }

        return MapearFalhaIdentity(resultado);
    }

    /// <inheritdoc />
    public async Task<ResultadoAcaoConta> TrocarPerfilAsync(Guid idUsuario, string codigoPerfil, CancellationToken tokenCancelamento = default)
    {
        await travaUltimoAdministrador.TravarAsync(tokenCancelamento);
        UsuarioAplicacao? usuario = await gerenciador.FindByIdAsync(idUsuario.ToString());
        if (usuario is null)
        {
            return ResultadoAcaoConta.UsuarioNaoEncontrado();
        }

        DetalheRegistroConta detalhe = new(usuario.CodigoPerfil, codigoPerfil);
        if (string.Equals(usuario.CodigoPerfil, codigoPerfil, StringComparison.Ordinal))
        {
            return ResultadoAcaoConta.PerfilJaAplicado(detalhe);
        }

        if (usuario.ContaSuporte && !string.Equals(codigoPerfil, CodigosPerfil.Administrador, StringComparison.Ordinal))
        {
            return ResultadoAcaoConta.SuporteExigeAdministrador(detalhe);
        }

        if (!catalogoPerfis.EhAdministradorPleno(codigoPerfil)
            && await travaUltimoAdministrador.EhUltimoAdministradorAsync(usuario, tokenCancelamento))
        {
            return ResultadoAcaoConta.UltimoAdministrador(detalhe);
        }

        usuario.CodigoPerfil = codigoPerfil;
        return await EncerrarSessoesEGravarAsync(usuario, detalhe, tokenCancelamento);
    }

    /// <inheritdoc />
    public async Task<ResultadoAcaoConta> DesativarContaAsync(
        Guid idUsuario,
        DateTimeOffset instante,
        MotivoSituacaoConta? motivo,
        CancellationToken tokenCancelamento = default)
    {
        await travaUltimoAdministrador.TravarAsync(tokenCancelamento);
        UsuarioAplicacao? usuario = await gerenciador.FindByIdAsync(idUsuario.ToString());
        if (usuario is null)
        {
            return ResultadoAcaoConta.UsuarioNaoEncontrado();
        }

        DetalheRegistroConta detalhe = new(MotivoSituacao: motivo);
        if (!usuario.EstaAtivo)
        {
            return ResultadoAcaoConta.SituacaoJaAplicada(detalhe);
        }

        if (await travaUltimoAdministrador.EhUltimoAdministradorAsync(usuario, tokenCancelamento))
        {
            return ResultadoAcaoConta.UltimoAdministrador(detalhe);
        }

        usuario.Desativar(instante, motivo);
        return await EncerrarSessoesEGravarAsync(usuario, detalhe, tokenCancelamento);
    }

    /// <inheritdoc />
    public async Task<ResultadoAcaoConta> ReativarContaAsync(
        Guid idUsuario,
        string senhaProvisoria,
        DateTimeOffset senhaProvisoriaAte,
        CancellationToken tokenCancelamento = default)
    {
        UsuarioAplicacao? usuario = await gerenciador.FindByIdAsync(idUsuario.ToString());
        if (usuario is null)
        {
            return ResultadoAcaoConta.UsuarioNaoEncontrado();
        }

        if (usuario.EstaAtivo)
        {
            return ResultadoAcaoConta.SituacaoJaAplicada();
        }

        if (await ValidarPoliticaAsync(usuario, senhaProvisoria) is { } recusa)
        {
            return recusa;
        }

        usuario.Reativar();
        usuario.PasswordHash = gerenciador.PasswordHasher.HashPassword(usuario, senhaProvisoria);
        usuario.SenhaProvisoriaAte = senhaProvisoriaAte;
        return await EncerrarSessoesEGravarAsync(usuario, null, tokenCancelamento);
    }

    /// <inheritdoc />
    public async Task<ResultadoAcaoConta> DesbloquearContaAsync(Guid idUsuario, DateTimeOffset instante, CancellationToken tokenCancelamento = default)
    {
        UsuarioAplicacao? usuario = await gerenciador.FindByIdAsync(idUsuario.ToString());
        if (usuario is null)
        {
            return ResultadoAcaoConta.UsuarioNaoEncontrado();
        }

        if (usuario.BloqueadaEm is null && !(usuario.LockoutEnd > instante))
        {
            return ResultadoAcaoConta.SituacaoJaAplicada();
        }

        usuario.Desbloquear();
        usuario.LockoutEnd = null;
        usuario.AccessFailedCount = 0;
        IdentityResult resultado = await gerenciador.UpdateAsync(usuario);
        return resultado.Succeeded ? ResultadoAcaoConta.Ok() : MapearFalhaIdentity(resultado);
    }

    /// <inheritdoc />
    public async Task<ResultadoAcaoConta> RedefinirSenhaAsync(
        Guid idUsuario,
        string novaSenha,
        DateTimeOffset senhaProvisoriaAte,
        CancellationToken tokenCancelamento = default)
    {
        UsuarioAplicacao? usuario = await gerenciador.FindByIdAsync(idUsuario.ToString());
        if (usuario is null)
        {
            return ResultadoAcaoConta.UsuarioNaoEncontrado();
        }

        if (await ValidarPoliticaAsync(usuario, novaSenha) is { } recusa)
        {
            return recusa;
        }

        usuario.PasswordHash = gerenciador.PasswordHasher.HashPassword(usuario, novaSenha);
        usuario.SenhaProvisoriaAte = senhaProvisoriaAte;
        usuario.AccessFailedCount = 0;
        usuario.LockoutEnd = null;
        return await EncerrarSessoesEGravarAsync(usuario, null, tokenCancelamento);
    }

    /// <inheritdoc />
    public async Task<ResultadoAcaoConta> RevogarSessoesAsync(Guid idUsuario, CancellationToken tokenCancelamento = default)
    {
        UsuarioAplicacao? usuario = await gerenciador.FindByIdAsync(idUsuario.ToString());
        if (usuario is null)
        {
            return ResultadoAcaoConta.UsuarioNaoEncontrado();
        }

        return await EncerrarSessoesEGravarAsync(usuario, null, tokenCancelamento);
    }

    /// <summary>
    /// Somente <c>ConcurrencyFailure</c> do Identity é conflito concorrente real;
    /// qualquer outro erro não previsto é <c>FALHA_INTERNA</c>, com o código do Identity no diagnóstico.
    /// </summary>
    private static ResultadoAcaoConta MapearFalhaIdentity(IdentityResult resultado)
    {
        IdentityError erro = resultado.Errors.FirstOrDefault(e =>
                e.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure))
            ?? resultado.Errors.FirstOrDefault()
            ?? new IdentityError { Code = "Desconhecido", Description = "Falha sem detalhe do Identity." };

        return erro.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)
            ? ResultadoAcaoConta.ConflitoConcorrente(erro.Description)
            : ResultadoAcaoConta.FalhaInterna($"Identity {erro.Code}: {erro.Description}");
    }

    private async Task<ResultadoAcaoConta?> ValidarPoliticaAsync(UsuarioAplicacao usuario, string senha)
    {
        foreach (IPasswordValidator<UsuarioAplicacao> validador in gerenciador.PasswordValidators)
        {
            IdentityResult validacao = await validador.ValidateAsync(gerenciador, usuario, senha);
            if (!validacao.Succeeded)
            {
                return ResultadoAcaoConta.SenhaForaDaPolitica(validacao.Errors.First().Description);
            }
        }

        return null;
    }

    /// <summary>
    /// Revoga todas as sessões da conta e grava as mudanças com SecurityStamp novo (o Identity persiste a
    /// conta inteira, conferindo o ConcurrencyStamp).
    /// </summary>
    private async Task<ResultadoAcaoConta> EncerrarSessoesEGravarAsync(
        UsuarioAplicacao usuario,
        DetalheRegistroConta? detalhe,
        CancellationToken tokenCancelamento)
    {
        await repositorioSessoes.RevogarTodasDaContaAsync(usuario.Id, tokenCancelamento);
        IdentityResult resultado = await gerenciador.UpdateSecurityStampAsync(usuario);
        return resultado.Succeeded ? ResultadoAcaoConta.Ok(detalhe) : MapearFalhaIdentity(resultado);
    }
}

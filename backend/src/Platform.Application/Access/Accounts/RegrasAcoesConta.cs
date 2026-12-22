namespace Platform.Application.Access.Accounts;

using Platform.Application.Access.Ports;
using Platform.Domain.Access;
using Platform.Domain.Results;

/// <summary>
/// Ações sobre uma conta, na ordem de <c>AccountAction</c> do contrato.
/// </summary>
public enum AcaoConta
{
    /// <summary>Corrigir nome e e-mail (só antes do primeiro acesso).</summary>
    CorrigirDados = 0,

    /// <summary>Trocar o perfil.</summary>
    TrocarPerfil = 1,

    /// <summary>Bloqueio administrativo.</summary>
    Bloquear = 2,

    /// <summary>Retirar o bloqueio administrativo e o temporário.</summary>
    Desbloquear = 3,

    /// <summary>Desativar.</summary>
    Desativar = 4,

    /// <summary>Reativar com senha provisória nova.</summary>
    Reativar = 5,

    /// <summary>Definir senha provisória nova.</summary>
    RedefinirSenha = 6,

    /// <summary>Encerrar todas as sessões.</summary>
    EncerrarSessoes = 7
}

/// <summary>
/// Conta autora de uma ação administrativa.
/// </summary>
/// <param name="IdUsuario">Conta autenticada.</param>
/// <param name="CodigoPerfil">Perfil vigente (nulo quando a conta sumiu).</param>
public sealed record AutorAcaoConta(Guid IdUsuario, string? CodigoPerfil);

/// <summary>
/// Estado da conta-alvo que as regras consideram, lido no mesmo instante da ação.
/// </summary>
/// <param name="IdUsuario">Conta-alvo.</param>
/// <param name="CodigoPerfil">Perfil atual.</param>
/// <param name="ContaSuporte">Conta de suporte.</param>
/// <param name="Desativada">Desativada.</param>
/// <param name="BloqueioAdministrativo">Com bloqueio administrativo.</param>
/// <param name="BloqueioTemporario">Com bloqueio temporário por tentativas vigente.</param>
/// <param name="PrimeiroAcessoConcluido">Já trocou a senha provisória da criação.</param>
public sealed record AlvoAcaoConta(
    Guid IdUsuario,
    string CodigoPerfil,
    bool ContaSuporte,
    bool Desativada,
    bool BloqueioAdministrativo,
    bool BloqueioTemporario,
    bool PrimeiroAcessoConcluido);

/// <summary>
/// Regras das ações administrativas sobre contas, na ordem
/// que decide o código quando várias se aplicam: própria conta → conta de suporte →
/// escalada → perfil desconhecido → desativada → situação já aplicada → primeiro acesso concluído. A regra do
/// último administrador depende da trava e da contagem no banco: fica com o repositório.
/// </summary>
/// <param name="perfis">Catálogo efetivo de perfis.</param>
public sealed class RegrasAcoesConta(ICatalogoPerfis perfis)
{
    private static readonly AcaoConta[] Todas = Enum.GetValues<AcaoConta>();

    /// <summary>
    /// Verifica uma ação sobre uma conta existente.
    /// </summary>
    /// <param name="autor">Conta autora.</param>
    /// <param name="alvo">Conta-alvo.</param>
    /// <param name="acao">Ação.</param>
    /// <param name="codigoPerfilNovo">Perfil novo, só em <see cref="AcaoConta.TrocarPerfil"/>.</param>
    /// <returns>O primeiro erro na ordem, ou <c>null</c> quando a ação passa.</returns>
    public Erro? Verificar(AutorAcaoConta autor, AlvoAcaoConta alvo, AcaoConta acao, string? codigoPerfilNovo = null)
    {
        ArgumentNullException.ThrowIfNull(autor);
        ArgumentNullException.ThrowIfNull(alvo);
        bool trocaPerfil = acao == AcaoConta.TrocarPerfil;
        if (alvo.IdUsuario == autor.IdUsuario)
        {
            return ErrosConta.PropriaAcaoVedada;
        }

        if (alvo.ContaSuporte && acao is not (AcaoConta.Bloquear or AcaoConta.Desbloquear or AcaoConta.Desativar))
        {
            return ErrosConta.SuporteProtegida;
        }

        if (!perfis.ContemConjunto(autor.CodigoPerfil, alvo.CodigoPerfil)
            || (trocaPerfil && !perfis.ContemConjunto(autor.CodigoPerfil, codigoPerfilNovo)))
        {
            return ErrosConta.EscaladaVedada;
        }

        if (trocaPerfil && !perfis.Conhece(codigoPerfilNovo))
        {
            return ErrosConta.PerfilDesconhecido;
        }

        if (alvo.Desativada)
        {
            return acao == AcaoConta.Reativar ? null : ErrosConta.Desativada;
        }

        bool jaAplicada = acao switch
        {
            AcaoConta.TrocarPerfil => string.Equals(alvo.CodigoPerfil, codigoPerfilNovo, StringComparison.Ordinal),
            AcaoConta.Bloquear => alvo.BloqueioAdministrativo,
            AcaoConta.Desbloquear => !alvo.BloqueioAdministrativo && !alvo.BloqueioTemporario,
            AcaoConta.Reativar => true,
            _ => false,
        };
        if (jaAplicada)
        {
            return ErrosConta.SituacaoJaAplicada;
        }

        return acao == AcaoConta.CorrigirDados && alvo.PrimeiroAcessoConcluido ? ErrosConta.PrimeiroAcessoConcluido : null;
    }

    /// <summary>
    /// Verifica a criação: escalada (o perfil da conta nova) → perfil desconhecido.
    /// </summary>
    /// <param name="autor">Conta autora.</param>
    /// <param name="codigoPerfil">Perfil da conta nova.</param>
    /// <returns>O erro, ou <c>null</c>.</returns>
    public Erro? VerificarCriacao(AutorAcaoConta autor, string codigoPerfil)
    {
        ArgumentNullException.ThrowIfNull(autor);
        if (!perfis.ContemConjunto(autor.CodigoPerfil, codigoPerfil))
        {
            return ErrosConta.EscaladaVedada;
        }

        return perfis.Conhece(codigoPerfil) ? null : ErrosConta.PerfilDesconhecido;
    }

    /// <summary>
    /// Ações que a conta autora pode fazer agora sobre a conta-alvo (<c>availableActions</c>): nenhuma sem
    /// <c>foundation.accounts.manage</c>; a troca de perfil só quando algum outro perfil do catálogo passa.
    /// </summary>
    /// <param name="autor">Conta autora.</param>
    /// <param name="alvo">Conta-alvo.</param>
    /// <returns>Ações na ordem do contrato.</returns>
    public IReadOnlyList<AcaoConta> AcoesDisponiveis(AutorAcaoConta autor, AlvoAcaoConta alvo)
    {
        ArgumentNullException.ThrowIfNull(autor);
        ArgumentNullException.ThrowIfNull(alvo);
        if (!perfis.PermissoesDo(autor.CodigoPerfil).Contains(CodigosPermissao.FundacaoContasGerenciar))
        {
            return [];
        }

        List<AcaoConta> acoes = [];
        foreach (AcaoConta acao in Todas)
        {
            bool passa = acao == AcaoConta.TrocarPerfil
                ? perfis.Perfis.Any(p => !string.Equals(p.Codigo, alvo.CodigoPerfil, StringComparison.Ordinal)
                    && Verificar(autor, alvo, acao, p.Codigo) is null)
                : Verificar(autor, alvo, acao) is null;
            if (passa)
            {
                acoes.Add(acao);
            }
        }

        return acoes;
    }
}

namespace Platform.Domain.Access;

/// <summary>
/// Operações de acesso registradas em <c>access.operacoes_acesso</c>: do host operacional e, a partir
/// da interface. <c>ConcederPermissao</c> e <c>RevogarPermissao</c> só existem em registros antigos.
/// </summary>
public enum TipoOperacaoAcesso
{
    /// <summary>Criação de conta local.</summary>
    CriarConta = 0,

    /// <summary>Desativação de conta (revoga sessões).</summary>
    DesativarConta = 1,

    /// <summary>Reativação de conta (não ressuscita sessões).</summary>
    ReativarConta = 2,

    /// <summary>Redefinição de senha (revoga sessões e remove lockout).</summary>
    RedefinirSenha = 3,

    /// <summary>Revogação de todas as sessões da conta.</summary>
    RevogarSessoes = 4,

    /// <summary>Concessão de permissão do catálogo.</summary>
    ConcederPermissao = 5,

    /// <summary>Retirada de permissão concedida.</summary>
    RevogarPermissao = 6,

    /// <summary>Remoção de sessões encerradas além da retenção.</summary>
    LimparSessoes = 7,

    /// <summary>Revogação de todas as sessões não revogadas da instalação (liberação após restauração).</summary>
    RevogarTodasSessoes = 8,

    /// <summary>Revisão humana de contas e permissões (liberação após restauração).</summary>
    RevisarAcesso = 9,

    /// <summary>Bloqueio administrativo da conta, com motivo (revoga sessões).</summary>
    BloquearConta = 10,

    /// <summary>Remoção do bloqueio administrativo e do temporário.</summary>
    DesbloquearConta = 11,

    /// <summary>Troca do perfil de acesso da conta (revoga sessões).</summary>
    TrocarPerfil = 12,

    /// <summary>Troca da senha pela própria pessoa (revoga as sessões e emite uma nova).</summary>
    TrocarPropriaSenha = 13,

    /// <summary>Correção de nome ou e-mail pelo administrador antes do primeiro acesso.</summary>
    CorrigirDadosConta = 14,

    /// <summary>Correção do próprio nome de exibição.</summary>
    CorrigirProprioNome = 15
}

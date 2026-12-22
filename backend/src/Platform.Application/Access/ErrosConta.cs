namespace Platform.Application.Access;

using Platform.Domain.Results;

/// <summary>
/// Catálogo dos erros de administração de contas e da própria conta (ADR 0003). Critério
/// 409 × 422 da ADR 0003 D5: conflito com o estado atual da conta → <see cref="TipoErro.Conflito"/>;
/// regra que vale independentemente do estado → <see cref="TipoErro.RegraNegocio"/>. Códigos
/// publicados nunca mudam de significado nem são reaproveitados.
/// </summary>
public static class ErrosConta
{
    /// <summary>Conta inexistente, só depois da permissão (404).</summary>
    public static readonly Erro NaoEncontrada = new("CONTA_NAO_ENCONTRADA", "Conta não encontrada.", TipoErro.NaoEncontrado);

    /// <summary>E-mail normalizado já pertence a outra conta, inclusive desativada (409).</summary>
    public static readonly Erro EmailJaCadastrado = new("CONTA_EMAIL_JA_CADASTRADO", "Já existe uma conta com este e-mail.", TipoErro.Conflito);

    /// <summary>A ação deixaria a empresa sem administrador ativo (409).</summary>
    public static readonly Erro UltimoAdministrador = new("CONTA_ULTIMO_ADMINISTRADOR", "A empresa precisa de ao menos um administrador ativo.", TipoErro.Conflito);

    /// <summary>Ação repetida sobre uma conta que já está na situação pedida (409).</summary>
    public static readonly Erro SituacaoJaAplicada = new("CONTA_SITUACAO_JA_APLICADA", "A conta já está nessa situação.", TipoErro.Conflito);

    /// <summary>Outra operação alterou a conta ao mesmo tempo (409).</summary>
    public static readonly Erro AlteracaoConcorrente = new("CONTA_ALTERACAO_CONCORRENTE", "A conta foi alterada por outra operação; tente de novo.", TipoErro.Conflito);

    /// <summary>Correção de nome ou e-mail depois do primeiro acesso (409).</summary>
    public static readonly Erro PrimeiroAcessoConcluido = new("CONTA_PRIMEIRO_ACESSO_CONCLUIDO", "A conta já fez o primeiro acesso.", TipoErro.Conflito);

    /// <summary>Ação diferente de reativar sobre conta desativada (409).</summary>
    public static readonly Erro Desativada = new("CONTA_DESATIVADA", "A conta está desativada.", TipoErro.Conflito);

    /// <summary>Troca da própria senha com a senha provisória vencida (409).</summary>
    public static readonly Erro SenhaProvisoriaVencida = new("CONTA_SENHA_PROVISORIA_VENCIDA", "A senha provisória venceu.", TipoErro.Conflito);

    /// <summary>Ação de administração sobre a própria conta (422).</summary>
    public static readonly Erro PropriaAcaoVedada = new("CONTA_PROPRIA_ACAO_VEDADA", "Esta ação não pode ser feita sobre a própria conta.", TipoErro.RegraNegocio);

    /// <summary>Perfil fora do catálogo efetivo (422).</summary>
    public static readonly Erro PerfilDesconhecido = new("CONTA_PERFIL_DESCONHECIDO", "Perfil desconhecido.", TipoErro.RegraNegocio);

    /// <summary>Perfil-alvo ou perfil atual da conta com permissão que o autor não tem (422).</summary>
    public static readonly Erro EscaladaVedada = new("CONTA_ESCALADA_VEDADA", "O perfil envolvido tem permissões que você não tem.", TipoErro.RegraNegocio);

    /// <summary>Ação vedada sobre a conta de suporte (422).</summary>
    public static readonly Erro SuporteProtegida = new("CONTA_SUPORTE_PROTEGIDA", "Esta ação não é permitida na conta de suporte.", TipoErro.RegraNegocio);

    /// <summary>Troca da própria senha com a senha atual errada (422).</summary>
    public static readonly Erro SenhaAtualIncorreta = new("CONTA_SENHA_ATUAL_INCORRETA", "Senha atual incorreta.", TipoErro.RegraNegocio);

    /// <summary>Nova senha igual à atual (422).</summary>
    public static readonly Erro SenhaIgualAtual = new("CONTA_SENHA_IGUAL_ATUAL", "A nova senha precisa ser diferente da atual.", TipoErro.RegraNegocio);
}

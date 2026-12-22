import type { ErroApi } from '../../api/categoriasErro';

/** Campos dos formulários de contas que podem receber erro do servidor. */
export type CampoConta = 'nome' | 'email' | 'perfil' | 'senha' | 'motivo';

/** Nomes JSON do contrato (chaves de `errors` do 400) → campos dos formulários. */
export const CAMPOS_CONTRATO_CONTA: Readonly<Record<string, CampoConta>> = {
    displayName: 'nome',
    email: 'email',
    profile: 'perfil',
    password: 'senha',
    reason: 'motivo',
};

interface MensagemCodigo {
    texto: string;
    /** Campo do formulário onde a mensagem aparece, quando o formulário tem esse campo. */
    campo?: CampoConta;
}

/** Códigos das rotas de contas → mensagem pt-BR. */
const POR_CODIGO: Readonly<Record<string, MensagemCodigo>> = {
    CONTA_EMAIL_JA_CADASTRADO: {
        texto: 'Já existe uma conta com este e-mail nesta empresa (inclusive desativada).',
        campo: 'email',
    },
    CONTA_ULTIMO_ADMINISTRADOR: {
        texto: 'A empresa precisa de ao menos um administrador ativo.',
    },
    CONTA_SITUACAO_JA_APLICADA: {
        texto: 'A conta já está nessa situação. A tela foi atualizada.',
    },
    CONTA_DESATIVADA: { texto: 'A conta está desativada. A tela foi atualizada.' },
    CONTA_ALTERACAO_CONCORRENTE: {
        texto: 'A conta mudou desde que a tela foi carregada. Confira e tente de novo.',
    },
    CONTA_PRIMEIRO_ACESSO_CONCLUIDO: {
        texto: 'A pessoa já fez o primeiro acesso: nome e e-mail não podem mais ser corrigidos. A tela foi atualizada.',
    },
    CONTA_SENHA_PROVISORIA_VENCIDA: {
        texto: 'A senha provisória da conta venceu. A tela foi atualizada.',
    },
    CONTA_PROPRIA_ACAO_VEDADA: { texto: 'Para alterar a sua conta, use Minha conta.' },
    CONTA_PERFIL_DESCONHECIDO: {
        texto: 'Este perfil não existe mais. Atualize a página e escolha outro.',
        campo: 'perfil',
    },
    CONTA_ESCALADA_VEDADA: {
        texto: 'Você não pode atribuir um perfil com permissões que você não tem.',
        campo: 'perfil',
    },
    CONTA_SUPORTE_PROTEGIDA: { texto: 'Esta ação não é permitida para a conta de suporte.' },
    CONTA_NAO_ENCONTRADA: { texto: 'Conta não encontrada.' },
};

/**
 * Mensagem própria das telas de contas para o erro, ou `null` quando vale a mensagem da
 * categoria (indisponibilidade e inesperado, com referência). Código lido do payload, nunca do
 * texto.
 */
export function mensagemErroConta(erro: ErroApi): MensagemCodigo | null {
    const porCodigo = erro.codigo === undefined ? undefined : POR_CODIGO[erro.codigo];
    if (porCodigo !== undefined) {
        return porCodigo;
    }
    if (erro.categoria === 'semPermissao') {
        return { texto: 'Você não tem permissão para esta ação.' };
    }
    if (erro.categoria === 'muitasTentativas') {
        const minutos = Math.max(1, Math.ceil((erro.retryAfterSegundos ?? 60) / 60));
        return {
            texto: `Muitas ações em pouco tempo. Tente novamente em cerca de ${String(minutos)} minuto(s).`,
        };
    }
    return null;
}

/** Espera de um 429 antes de liberar o envio de novo, em milissegundos (sem `Retry-After`: 60 s). */
export function esperaLimite(erro: ErroApi): number | null {
    if (erro.categoria !== 'muitasTentativas') {
        return null;
    }
    const SEGUNDOS_PADRAO = 60;
    return (erro.retryAfterSegundos ?? SEGUNDOS_PADRAO) * 1000;
}

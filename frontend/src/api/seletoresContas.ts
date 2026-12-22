import type {
    AccountAction,
    AccountStatus,
    AccountSummary,
    LastAccessState,
    StatusReason,
} from './tipos';

/**
 * Seletores puros das contas: resposta da API → textos da tela. Sem regra
 * de negócio: só apresentação do que o servidor calculou. Datas no fuso do navegador.
 */

/** Tom visual de um selo (o texto sempre diz a situação; a cor só reforça). */
export type TomSeloConta = 'neutro' | 'sucesso' | 'aviso' | 'perigo' | 'info';

export interface Selo {
    texto: string;
    tom: TomSeloConta;
}

const FORMATO_DATA = new Intl.DateTimeFormat('pt-BR', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
});

const FORMATO_HORA = new Intl.DateTimeFormat('pt-BR', { hour: '2-digit', minute: '2-digit' });

/** "15/12/2026". */
export function formatarData(instante: string): string {
    return FORMATO_DATA.format(new Date(instante));
}

/** "15/12/2026 22:30". */
export function formatarDataHora(instante: string): string {
    const data = new Date(instante);
    return `${FORMATO_DATA.format(data)} ${FORMATO_HORA.format(data)}`;
}

const SITUACOES: Readonly<Record<AccountStatus, Selo>> = {
    active: { texto: 'Ativa', tom: 'sucesso' },
    blocked: { texto: 'Bloqueada', tom: 'aviso' },
    deactivated: { texto: 'Desativada', tom: 'neutro' },
};

/**
 * Situação exibida. Bloqueio temporário por tentativas mostra o término ("até 14:35");
 * com bloqueio administrativo, o término do temporário não é o fim do bloqueio e não aparece.
 */
export function rotuloSituacao(conta: {
    status: AccountStatus;
    temporaryBlockUntil?: string | undefined;
    administrativeBlock?: boolean | undefined;
}): Selo {
    const selo = SITUACOES[conta.status];
    if (
        conta.status === 'blocked' &&
        conta.temporaryBlockUntil !== undefined &&
        conta.administrativeBlock !== true
    ) {
        return {
            ...selo,
            texto: `${selo.texto} até ${FORMATO_HORA.format(new Date(conta.temporaryBlockUntil))}`,
        };
    }
    return selo;
}

/** Selos além da situação: "Suporte" e a situação da senha provisória. */
export function selosConta(conta: Pick<AccountSummary, 'isSupport' | 'passwordStatus'>): Selo[] {
    const selos: Selo[] = [];
    if (conta.isSupport) {
        selos.push({ texto: 'Suporte', tom: 'info' });
    }
    if (conta.passwordStatus === 'provisional') {
        selos.push({ texto: 'Senha provisória pendente', tom: 'aviso' });
    } else if (conta.passwordStatus === 'provisionalExpired') {
        selos.push({ texto: 'Senha provisória vencida', tom: 'perigo' });
    }
    return selos;
}

/** Último acesso: data, "Nunca entrou" ou "Sem registro" (contas antigas). */
export function rotuloUltimoAcesso(conta: {
    lastAccessState: LastAccessState;
    lastAccessAt?: string | undefined;
}): string {
    if (conta.lastAccessState === 'recorded' && conta.lastAccessAt !== undefined) {
        return formatarData(conta.lastAccessAt);
    }
    return conta.lastAccessState === 'never' ? 'Nunca entrou' : 'Sem registro';
}

const MOTIVOS: Readonly<Record<StatusReason, string>> = {
    dismissal: 'Desligamento',
    leave: 'Afastamento',
    suspectedMisuse: 'Suspeita de uso indevido',
    other: 'Outro',
};

/** Motivos na ordem do contrato, para os `<select>` de bloquear e desativar. */
export const MOTIVOS_SITUACAO: readonly StatusReason[] = [
    'dismissal',
    'leave',
    'suspectedMisuse',
    'other',
];

export function rotuloMotivo(motivo: StatusReason): string {
    return MOTIVOS[motivo];
}

const ACOES: Readonly<Record<AccountAction, string>> = {
    correctData: 'Corrigir dados',
    changeProfile: 'Trocar perfil',
    block: 'Bloquear',
    unblock: 'Desbloquear',
    deactivate: 'Desativar',
    reactivate: 'Reativar',
    resetPassword: 'Redefinir senha',
    endSessions: 'Encerrar sessões',
};

export function rotuloAcao(acao: AccountAction): string {
    return ACOES[acao];
}

import { describe, expect, it } from 'vitest';
import {
    formatarData,
    formatarDataHora,
    rotuloAcao,
    rotuloMotivo,
    rotuloSituacao,
    rotuloUltimoAcesso,
    selosConta,
} from './seletoresContas';
import type { AccountSummary } from './tipos';

// Fuso dos testes: America/Sao_Paulo (UTC-3, `preparacaoTestes.ts`).
const CONTA: AccountSummary = {
    id: '0190a8b2-cccc-7000-8000-00000000000c',
    displayName: 'Carla Dias',
    email: 'carla@exemplo.com',
    profile: { code: 'usuario', name: 'Usuário' },
    status: 'active',
    isSupport: false,
    passwordStatus: 'definitive',
    createdAt: '2026-12-01T12:00:00Z',
    lastAccessAt: '2026-12-15T13:00:00Z',
    lastAccessState: 'recorded',
};

describe('seletoresContas — situação', () => {
    it.each([
        ['active', undefined, undefined, 'Ativa', 'sucesso'],
        ['blocked', undefined, undefined, 'Bloqueada', 'aviso'],
        ['blocked', '2026-12-15T17:35:00Z', undefined, 'Bloqueada até 14:35', 'aviso'],
        ['blocked', '2026-12-15T17:35:00Z', true, 'Bloqueada', 'aviso'],
        ['deactivated', undefined, true, 'Desativada', 'neutro'],
    ] as const)(
        'status %s, bloqueio temporário até %s, administrativo %s → "%s" (%s)',
        (status, ate, administrativo, texto, tom) => {
            // Arrange
            const conta = {
                status,
                ...(ate === undefined ? {} : { temporaryBlockUntil: ate }),
                ...(administrativo === undefined ? {} : { administrativeBlock: administrativo }),
            };

            // Act
            const rotulo = rotuloSituacao(conta);

            // Assert
            expect(rotulo).toEqual({ texto, tom });
        },
    );
});

describe('seletoresContas — selos', () => {
    it('conta comum com senha definitiva: nenhum selo', () => {
        // Arrange / Act
        const selos = selosConta(CONTA);

        // Assert
        expect(selos).toEqual([]);
    });

    it('suporte com provisória pendente: "Suporte" e "Senha provisória pendente", sempre com texto', () => {
        // Arrange
        const conta = { ...CONTA, isSupport: true, passwordStatus: 'provisional' } as const;

        // Act
        const selos = selosConta(conta);

        // Assert
        expect(selos).toEqual([
            { texto: 'Suporte', tom: 'info' },
            { texto: 'Senha provisória pendente', tom: 'aviso' },
        ]);
    });

    it('provisória vencida → "Senha provisória vencida"', () => {
        // Arrange
        const conta = { ...CONTA, passwordStatus: 'provisionalExpired' } as const;

        // Act
        const selos = selosConta(conta);

        // Assert
        expect(selos).toEqual([{ texto: 'Senha provisória vencida', tom: 'perigo' }]);
    });
});

describe('seletoresContas — último acesso e datas', () => {
    it.each([
        ['recorded', '2026-12-15T13:00:00Z', '15/12/2026'],
        ['never', undefined, 'Nunca entrou'],
        ['unknown', undefined, 'Sem registro'],
    ] as const)('%s → "%s"', (estado, instante, esperado) => {
        // Arrange
        const semInstante: AccountSummary = { ...CONTA };
        delete semInstante.lastAccessAt;
        const conta = {
            ...semInstante,
            lastAccessState: estado,
            ...(instante === undefined ? {} : { lastAccessAt: instante }),
        };

        // Act
        const rotulo = rotuloUltimoAcesso(conta);

        // Assert
        expect(rotulo).toBe(esperado);
    });

    it('datas no fuso do navegador: dia e dia com hora', () => {
        // Arrange
        const instante = '2026-12-16T01:30:00Z';

        // Act
        const data = formatarData(instante);
        const dataHora = formatarDataHora(instante);

        // Assert
        expect(data).toBe('15/12/2026');
        expect(dataHora).toBe('15/12/2026 22:30');
    });
});

describe('seletoresContas — rótulos de motivo e ação', () => {
    it.each([
        ['dismissal', 'Desligamento'],
        ['leave', 'Afastamento'],
        ['suspectedMisuse', 'Suspeita de uso indevido'],
        ['other', 'Outro'],
    ] as const)('motivo %s → "%s"', (motivo, rotulo) => {
        // Arrange / Act / Assert
        expect(rotuloMotivo(motivo)).toBe(rotulo);
    });

    it.each([
        ['correctData', 'Corrigir dados'],
        ['changeProfile', 'Trocar perfil'],
        ['block', 'Bloquear'],
        ['unblock', 'Desbloquear'],
        ['deactivate', 'Desativar'],
        ['reactivate', 'Reativar'],
        ['resetPassword', 'Redefinir senha'],
        ['endSessions', 'Encerrar sessões'],
    ] as const)('ação %s → "%s"', (acao, rotulo) => {
        // Arrange / Act / Assert
        expect(rotuloAcao(acao)).toBe(rotulo);
    });
});

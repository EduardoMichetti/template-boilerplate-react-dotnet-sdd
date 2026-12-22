// Apoio dos testes das telas de contas: dados sintéticos, sessão de administrador e rotas. Só os
// testes importam este arquivo.
import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { FetchSimulado, json } from '../../api/simulacaoFetch';
import type {
    AccountDetail,
    AccountPage,
    AccountSummary,
    CurrentUser,
    ProfileList,
} from '../../api/tipos';
import { contextoDe, ROTAS, TENANT, TOKEN, USUARIO_A } from '../../app/aplicacaoTeste';

export const LER = 'foundation.accounts.read';
export const GERIR = 'foundation.accounts.manage';

/** Administrador autenticado (perfil `administrador`). */
export const ADMINISTRADOR: CurrentUser = {
    ...USUARIO_A,
    id: '0190a8b2-dddd-7000-8000-00000000000d',
    email: 'admin@exemplo.com',
    displayName: 'Paula Gestora',
    profile: { code: 'administrador', name: 'Administrador' },
};

export const ID_ANA = '0190a8b2-1111-7000-8000-0000000000a1';
export const ID_BRUNO = '0190a8b2-2222-7000-8000-0000000000b2';

export const ANA: AccountSummary = {
    id: ID_ANA,
    displayName: 'Ana Lima',
    email: 'ana@exemplo.com',
    profile: { code: 'usuario', name: 'Usuário' },
    status: 'active',
    isSupport: false,
    passwordStatus: 'definitive',
    createdAt: '2026-12-01T12:00:00Z',
    lastAccessAt: '2026-12-15T13:00:00Z',
    lastAccessState: 'recorded',
};

export const BRUNO: AccountSummary = {
    id: ID_BRUNO,
    displayName: 'Bruno Reis',
    email: 'bruno@exemplo.com',
    profile: { code: 'usuario', name: 'Usuário' },
    status: 'blocked',
    temporaryBlockUntil: '2026-12-15T17:35:00Z',
    isSupport: false,
    passwordStatus: 'provisional',
    createdAt: '2026-12-02T12:00:00Z',
    lastAccessState: 'never',
};

/** Detalhe da Ana com todas as ações que o servidor oferece a uma conta comum ativa. */
export const DETALHE_ANA: AccountDetail = {
    ...ANA,
    administrativeBlock: false,
    firstAccessCompleted: true,
    updatedAt: '2026-12-15T13:00:00Z',
    availableActions: ['changeProfile', 'block', 'deactivate', 'resetPassword', 'endSessions'],
};

export const PERFIS: ProfileList = {
    items: [
        {
            code: 'administrador',
            name: 'Administrador',
            permissions: [],
            assignable: true,
        },
        { code: 'usuario', name: 'Usuário', permissions: [], assignable: true },
        { code: 'auditor', name: 'Auditor', permissions: [], assignable: false },
    ],
};

/** Página da lista com os totais coerentes. */
export function pagina(
    itens: AccountSummary[],
    numero = 1,
    totalItens = itens.length,
    tamanho = 20,
): AccountPage {
    return {
        items: itens,
        page: numero,
        pageSize: tamanho,
        totalItems: totalItens,
        totalPages: Math.ceil(totalItens / tamanho),
    };
}

export const ROTAS_CONTAS = {
    lista: (consulta = '') => `GET /api/v1/accounts${consulta === '' ? '' : `?${consulta}`}`,
    detalhe: (id: string) => `GET /api/v1/accounts/${id}`,
    perfis: 'GET /api/v1/profiles',
    criar: 'POST /api/v1/accounts',
    corrigir: (id: string) => `PATCH /api/v1/accounts/${id}`,
    comando: (id: string, sufixo: string) => `POST /api/v1/accounts/${id}/${sufixo}`,
} as const;

/**
 * Sessão aberta do administrador, com `/context` 200 sempre (permissões pedidas), perfis 200
 * sempre e o token CSRF sempre disponível.
 */
export function simularSessaoAdministrador(
    permissoes: readonly string[] = [LER, GERIR],
    simulado: FetchSimulado = new FetchSimulado(),
): FetchSimulado {
    const contexto = {
        ...contextoDe(ADMINISTRADOR),
        permissions: ['foundation.context.read', ...permissoes],
    };
    return simulado
        .sempre(ROTAS.tenant, () => json(200, TENANT))
        .responder(ROTAS.me, json(200, ADMINISTRADOR))
        .sempre(ROTAS.contexto, () => json(200, contexto))
        .sempre(ROTAS_CONTAS.perfis, () => json(200, PERFIS))
        .sempre(ROTAS.token, () => json(200, TOKEN));
}

/** Abre o diálogo de ações da conta pelo botão "Ações" e o devolve. */
export async function abrirAcoes(nomeConta: string): Promise<HTMLElement> {
    await userEvent.click(
        await screen.findByRole('button', { name: `Ações da conta de ${nomeConta}` }),
    );
    return screen.findByRole('dialog', { name: `Ações da conta de ${nomeConta}` });
}

/** Abre o diálogo de ações e escolhe uma ação no passo 1. */
export async function escolherAcao(nomeConta: string, rotulo: string): Promise<void> {
    const dialogo = await abrirAcoes(nomeConta);
    await userEvent.click(await within(dialogo).findByRole('button', { name: rotulo }));
}

/** Rótulos das ações oferecidas no passo 1 do diálogo aberto. */
export async function acoesDoDialogo(): Promise<string[]> {
    const lista = await within(await screen.findByRole('dialog')).findByRole('list', {
        name: 'Ações disponíveis',
    });
    return within(lista)
        .getAllByRole('button')
        .map((botao) => botao.textContent);
}

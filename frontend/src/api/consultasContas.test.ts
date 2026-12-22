import { QueryClientProvider, useQuery, type QueryClient } from '@tanstack/react-query';
import { act, renderHook, waitFor } from '@testing-library/react';
import { createElement, type ReactNode } from 'react';
import { describe, expect, it } from 'vitest';
import { ErroApi } from './categoriasErro';
import { ClienteApi } from './ClienteApi';
import { criarClienteConsultas } from './clienteConsultas';
import {
    chavesContas,
    normalizarFiltrosLista,
    opcoesConta,
    opcoesListaContas,
    useComandoConta,
    useCriarConta,
} from './consultasContas';
import { chavesPerfis } from './consultasPerfis';
import { ProvedorClienteApi } from './contextoClienteApi';
import { FetchSimulado, json, problema } from './simulacaoFetch';
import type { AccountDetail, AccountPage } from './tipos';

const ID = '0190a8b2-cccc-7000-8000-00000000000c';
const TOKEN = { requestToken: 'token-csrf', headerName: 'X-CSRF-TOKEN' };

const DETALHE: AccountDetail = {
    id: ID,
    displayName: 'Carla Dias',
    email: 'carla@exemplo.com',
    profile: { code: 'usuario', name: 'Usuário' },
    status: 'active',
    isSupport: false,
    passwordStatus: 'definitive',
    createdAt: '2026-12-01T12:00:00Z',
    lastAccessAt: '2026-12-15T13:00:00Z',
    lastAccessState: 'recorded',
    administrativeBlock: false,
    firstAccessCompleted: true,
    updatedAt: '2026-12-15T13:00:00Z',
    availableActions: ['changeProfile', 'block', 'deactivate', 'resetPassword', 'endSessions'],
};

const PAGINA: AccountPage = {
    items: [],
    page: 1,
    pageSize: 20,
    totalItems: 0,
    totalPages: 0,
};

function montar(simulado: FetchSimulado) {
    const cliente = new ClienteApi({ fetch: simulado.fetch });
    const clienteConsultas: QueryClient = criarClienteConsultas();
    const envoltorio = ({ children }: { children: ReactNode }) =>
        createElement(
            QueryClientProvider,
            { client: clienteConsultas },
            createElement(ProvedorClienteApi, { cliente, children }),
        );
    return { cliente, clienteConsultas, envoltorio };
}

describe('consultasContas — fábrica de chaves', () => {
    it('níveis começam pelo dono: todas → listas → lista(filtros) → detalhes → detalhe(id)', () => {
        // Arrange / Act / Assert
        expect(chavesContas.todas).toEqual(['foundation', 'accounts']);
        expect(chavesContas.listas()).toEqual(['foundation', 'accounts', 'lista']);
        expect(chavesContas.lista({ status: 'blocked' })).toEqual([
            'foundation',
            'accounts',
            'lista',
            { status: 'blocked' },
        ]);
        expect(chavesContas.detalhes()).toEqual(['foundation', 'accounts', 'detalhe']);
        expect(chavesContas.detalhe(ID)).toEqual(['foundation', 'accounts', 'detalhe', ID]);
        expect(chavesPerfis.todos).toEqual(['foundation', 'profiles']);
    });

    it('mesma visão gera a mesma chave: sem undefined, sem busca vazia e sem os padrões', () => {
        // Arrange
        const explicita = {
            search: '  ana  ',
            status: undefined,
            profile: 'usuario',
            sort: 'name',
            page: 1,
        } as const;

        // Act
        const normalizados = normalizarFiltrosLista(explicita);

        // Assert
        expect(normalizados).toEqual({ search: 'ana', profile: 'usuario' });
        expect(Object.keys(normalizados)).toEqual(['search', 'profile']);
        expect(chavesContas.lista(explicita)).toEqual(
            chavesContas.lista({ profile: 'usuario', search: 'ana' }),
        );
        expect(normalizarFiltrosLista({ search: '   ', page: 3, sort: 'lastAccess' })).toEqual({
            sort: 'lastAccess',
            page: 3,
        });
    });

    it('opcoesListaContas mantém a página anterior enquanto a nova carrega (keepPreviousData)', () => {
        // Arrange
        const { cliente } = montar(new FetchSimulado());

        // Act
        const opcoes = opcoesListaContas(cliente, { page: 2 });
        const anterior = { ...PAGINA, page: 1 };
        const placeholder =
            typeof opcoes.placeholderData === 'function'
                ? opcoes.placeholderData(anterior, undefined)
                : undefined;

        // Assert
        expect(opcoes.queryKey).toEqual(chavesContas.lista({ page: 2 }));
        expect(placeholder).toBe(anterior);
    });

    it('lista consulta GET /accounts com os parâmetros do contrato em ordem estável', async () => {
        // Arrange
        const url =
            '/api/v1/accounts?search=ana&status=blocked&profile=usuario&lastAccess=over30&sort=lastAccess&page=2';
        const simulado = new FetchSimulado().responder(`GET ${url}`, json(200, PAGINA));
        const { cliente, envoltorio } = montar(simulado);

        // Act
        const { result } = renderHook(
            () =>
                useQuery(
                    opcoesListaContas(cliente, {
                        page: 2,
                        sort: 'lastAccess',
                        lastAccess: 'over30',
                        profile: 'usuario',
                        status: 'blocked',
                        search: 'ana',
                    }),
                ),
            { wrapper: envoltorio },
        );

        // Assert
        await waitFor(() => {
            expect(result.current.isSuccess).toBe(true);
        });
        expect(result.current.data).toEqual(PAGINA);
        expect(simulado.rotas()).toEqual([`GET ${url}`]);
    });

    it('retry: false — falha da consulta do detalhe faz uma única chamada e preserva o código', async () => {
        // Arrange
        const simulado = new FetchSimulado().responder(
            `GET /api/v1/accounts/${ID}`,
            problema(503, 'DEPENDENCY_UNAVAILABLE'),
        );
        const { cliente, envoltorio } = montar(simulado);

        // Act
        const { result } = renderHook(() => useQuery(opcoesConta(cliente, ID)), {
            wrapper: envoltorio,
        });

        // Assert
        await waitFor(() => {
            expect(result.current.isError).toBe(true);
        });
        expect(result.current.error).toBeInstanceOf(ErroApi);
        expect((result.current.error as ErroApi).codigo).toBe('DEPENDENCY_UNAVAILABLE');
        expect(simulado.chamadasDe(`GET /api/v1/accounts/${ID}`)).toHaveLength(1);
    });
});

describe('consultasContas — mutações', () => {
    it('sucesso grava o detalhe devolvido e invalida só as listas', async () => {
        // Arrange
        const bloqueada: AccountDetail = {
            ...DETALHE,
            status: 'blocked',
            administrativeBlock: true,
            blockReason: 'leave',
        };
        const simulado = new FetchSimulado()
            .responder('GET /api/v1/antiforgery-token', json(200, TOKEN))
            .responder(`POST /api/v1/accounts/${ID}/block`, json(200, bloqueada));
        const { clienteConsultas, envoltorio } = montar(simulado);
        clienteConsultas.setQueryData(chavesContas.detalhe(ID), DETALHE);
        clienteConsultas.setQueryData(chavesContas.lista({}), PAGINA);
        clienteConsultas.setQueryData(chavesPerfis.todos, { items: [] });
        clienteConsultas.setQueryData(['foundation', 'context'], { permissions: [] });
        const { result } = renderHook(() => useComandoConta(), { wrapper: envoltorio });

        // Act
        await act(async () => {
            await result.current.mutateAsync({
                id: ID,
                comando: { acao: 'block', motivo: 'leave' },
            });
        });

        // Assert
        expect(clienteConsultas.getQueryData(chavesContas.detalhe(ID))).toEqual(bloqueada);
        expect(clienteConsultas.getQueryState(chavesContas.lista({}))?.isInvalidated).toBe(true);
        expect(clienteConsultas.getQueryState(chavesContas.detalhe(ID))?.isInvalidated).toBe(false);
        expect(clienteConsultas.getQueryState(chavesPerfis.todos)?.isInvalidated).toBe(false);
        expect(clienteConsultas.getQueryState(['foundation', 'context'])?.isInvalidated).toBe(
            false,
        );
        const chamada = simulado.chamadasDe(`POST /api/v1/accounts/${ID}/block`)[0];
        expect(chamada?.corpo).toBe(JSON.stringify({ reason: 'leave' }));
        expect(chamada?.cabecalhos.get('X-CSRF-TOKEN')).toBe('token-csrf');
    });

    it.each([
        ['correctData', 'PATCH', '', { displayName: 'Carla Souza' }],
        ['changeProfile', 'POST', '/change-profile', { profile: 'administrador' }],
        ['unblock', 'POST', '/unblock', undefined],
        ['deactivate', 'POST', '/deactivate', { reason: 'dismissal' }],
        ['reactivate', 'POST', '/reactivate', { password: 'Provisoria#2026x' }],
        ['resetPassword', 'POST', '/reset-password', { password: 'Provisoria#2026y' }],
        ['endSessions', 'POST', '/end-sessions', undefined],
    ] as const)(
        'comando %s → %s /accounts/{id}%s com o corpo do contrato',
        async (acao, metodo, sufixo, corpo) => {
            // Arrange
            const rota = `${metodo} /api/v1/accounts/${ID}${sufixo}`;
            const simulado = new FetchSimulado()
                .responder('GET /api/v1/antiforgery-token', json(200, TOKEN))
                .responder(rota, json(200, DETALHE));
            const { envoltorio } = montar(simulado);
            const { result } = renderHook(() => useComandoConta(), { wrapper: envoltorio });
            const comandos = {
                correctData: { acao: 'correctData', dados: { displayName: 'Carla Souza' } },
                changeProfile: { acao: 'changeProfile', perfil: 'administrador' },
                unblock: { acao: 'unblock' },
                deactivate: { acao: 'deactivate', motivo: 'dismissal' },
                reactivate: { acao: 'reactivate', senha: 'Provisoria#2026x' },
                resetPassword: { acao: 'resetPassword', senha: 'Provisoria#2026y' },
                endSessions: { acao: 'endSessions' },
            } as const;

            // Act
            await act(async () => {
                await result.current.mutateAsync({ id: ID, comando: comandos[acao] });
            });

            // Assert
            expect(simulado.chamadasDe(rota)).toHaveLength(1);
            expect(simulado.chamadasDe(rota)[0]?.corpo).toBe(
                corpo === undefined ? undefined : JSON.stringify(corpo),
            );
        },
    );

    it('409 invalida o detalhe (a tela relê o estado atual) e não repete a gravação', async () => {
        // Arrange
        const rota = `POST /api/v1/accounts/${ID}/end-sessions`;
        const simulado = new FetchSimulado()
            .responder('GET /api/v1/antiforgery-token', json(200, TOKEN))
            .responder(rota, problema(409, 'CONTA_ALTERACAO_CONCORRENTE'));
        const { clienteConsultas, envoltorio } = montar(simulado);
        clienteConsultas.setQueryData(chavesContas.detalhe(ID), DETALHE);
        const { result } = renderHook(() => useComandoConta(), { wrapper: envoltorio });

        // Act
        await act(async () => {
            await result.current
                .mutateAsync({ id: ID, comando: { acao: 'endSessions' } })
                .catch(() => undefined);
        });

        // Assert
        expect(clienteConsultas.getQueryState(chavesContas.detalhe(ID))?.isInvalidated).toBe(true);
        expect(clienteConsultas.getQueryData(chavesContas.detalhe(ID))).toEqual(DETALHE);
        expect(simulado.chamadasDe(rota)).toHaveLength(1);
    });

    it('422 não invalida o detalhe (a regra não muda o estado da conta)', async () => {
        // Arrange
        const rota = `POST /api/v1/accounts/${ID}/block`;
        const simulado = new FetchSimulado()
            .responder('GET /api/v1/antiforgery-token', json(200, TOKEN))
            .responder(rota, problema(422, 'CONTA_SUPORTE_PROTEGIDA'));
        const { clienteConsultas, envoltorio } = montar(simulado);
        clienteConsultas.setQueryData(chavesContas.detalhe(ID), DETALHE);
        const { result } = renderHook(() => useComandoConta(), { wrapper: envoltorio });

        // Act
        await act(async () => {
            await result.current
                .mutateAsync({ id: ID, comando: { acao: 'block', motivo: 'other' } })
                .catch(() => undefined);
        });

        // Assert
        expect(clienteConsultas.getQueryState(chavesContas.detalhe(ID))?.isInvalidated).toBe(false);
    });

    it('retry: false — mutação com 503 é enviada uma única vez', async () => {
        // Arrange
        const rota = 'POST /api/v1/accounts';
        const simulado = new FetchSimulado()
            .responder('GET /api/v1/antiforgery-token', json(200, TOKEN))
            .responder(rota, problema(503, 'DEPENDENCY_UNAVAILABLE'));
        const { envoltorio } = montar(simulado);
        const { result } = renderHook(() => useCriarConta(), { wrapper: envoltorio });

        // Act
        await act(async () => {
            await result.current
                .mutateAsync({
                    displayName: 'Carla Dias',
                    email: 'carla@exemplo.com',
                    profile: 'usuario',
                    password: 'Provisoria#2026x',
                })
                .catch(() => undefined);
        });

        // Assert
        expect(simulado.chamadasDe(rota)).toHaveLength(1);
    });

    it('criação grava o detalhe da conta nova e invalida só as listas', async () => {
        // Arrange
        const simulado = new FetchSimulado()
            .responder('GET /api/v1/antiforgery-token', json(200, TOKEN))
            .responder('POST /api/v1/accounts', json(201, DETALHE));
        const { clienteConsultas, envoltorio } = montar(simulado);
        clienteConsultas.setQueryData(chavesContas.lista({}), PAGINA);
        const { result } = renderHook(() => useCriarConta(), { wrapper: envoltorio });

        // Act
        let criada: AccountDetail | undefined;
        await act(async () => {
            criada = await result.current.mutateAsync({
                displayName: 'Carla Dias',
                email: 'carla@exemplo.com',
                profile: 'usuario',
                password: 'Provisoria#2026x',
            });
        });

        // Assert
        expect(criada).toEqual(DETALHE);
        expect(clienteConsultas.getQueryData(chavesContas.detalhe(ID))).toEqual(DETALHE);
        expect(clienteConsultas.getQueryState(chavesContas.lista({}))?.isInvalidated).toBe(true);
    });
});

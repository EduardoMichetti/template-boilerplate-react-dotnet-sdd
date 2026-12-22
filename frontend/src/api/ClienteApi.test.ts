import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { vigiarArmazenamento } from '../preparacaoTestes';
import { ClienteApi, ErroLeituraDescartada, type OuvinteSessao } from './ClienteApi';
import { ErroApi, mensagemErro, mostraReferencia } from './categoriasErro';
import { ErroGravacaoNaoEnviada } from './ErroGravacaoNaoEnviada';

const TENANT = '0190a8b2-1111-7000-8000-000000000001';
const TRACE = '0123456789abcdef0123456789abcdef';

function json(status: number, corpo: unknown, cabecalhos: Record<string, string> = {}): Response {
    return new Response(JSON.stringify(corpo), {
        status,
        headers: { 'Content-Type': 'application/json', ...cabecalhos },
    });
}

function problema(status: number, code: string, cabecalhos: Record<string, string> = {}): Response {
    return new Response(
        JSON.stringify({ type: 'about:blank', title: 'Problema', status, code, traceId: TRACE }),
        { status, headers: { 'Content-Type': 'application/problem+json', ...cabecalhos } },
    );
}

const TOKEN = { requestToken: 'token-csrf', headerName: 'X-CSRF-TOKEN' };
const CONTEXTO = { user: {}, tenant: {}, permissions: [], permissionDetails: [], modules: [] };

interface Chamada {
    url: string;
    metodo: string;
    cabecalhos: Headers;
    credenciais: RequestCredentials | undefined;
}

function criarCliente(respostas: (Response | Error | (() => Promise<Response>))[]) {
    const chamadas: Chamada[] = [];
    const fila = [...respostas];
    const fetchFalso = vi.fn((entrada: RequestInfo | URL, init?: RequestInit) => {
        chamadas.push({
            url:
                typeof entrada === 'string'
                    ? entrada
                    : entrada instanceof URL
                      ? entrada.href
                      : entrada.url,
            metodo: init?.method ?? 'GET',
            cabecalhos: new Headers(init?.headers),
            credenciais: init?.credentials,
        });
        const proxima = fila.shift();
        if (proxima === undefined) {
            return Promise.reject(new Error('Chamada não esperada pelo teste.'));
        }
        if (proxima instanceof Error) {
            return Promise.reject(proxima);
        }
        return typeof proxima === 'function' ? proxima() : Promise.resolve(proxima);
    });
    const ouvinte: OuvinteSessao = {
        aoSessaoEncerrada: vi.fn(),
        aoEmpresaIndisponivel: vi.fn(),
        aoTrocaSenhaExigida: vi.fn(),
    };
    const cliente = new ClienteApi({ fetch: fetchFalso });
    cliente.definirTenant(TENANT);
    cliente.definirOuvinte(ouvinte);
    return { cliente, chamadas, ouvinte, fila, fetchFalso };
}

/** Deixa as promessas e microtarefas pendentes avançarem. */
async function esvaziar(): Promise<void> {
    for (let i = 0; i < 5; i += 1) {
        await Promise.resolve();
        await new Promise((resolver) => setTimeout(resolver, 0));
    }
}

describe('ClienteApi', () => {
    let armazenamento: string[];

    beforeEach(() => {
        armazenamento = vigiarArmazenamento();
    });

    afterEach(() => {
        expect(armazenamento).toEqual([]);
    });

    it('usa same-origin e envia X-Tenant-Id em toda rota exceto /api/v1/tenant', async () => {
        const { cliente, chamadas } = criarCliente([
            json(200, { id: TENANT, displayName: 'Empresa', buildId: 'b' }),
            json(200, { id: 'u' }),
            json(200, CONTEXTO),
        ]);

        await cliente.obterTenant();
        await cliente.obterUsuarioAtual();
        await cliente.obterContexto();

        expect(chamadas.map((c) => c.url)).toEqual([
            '/api/v1/tenant',
            '/api/v1/me',
            '/api/v1/context',
        ]);
        expect(chamadas.every((c) => c.credenciais === 'same-origin')).toBe(true);
        expect(chamadas[0]?.cabecalhos.has('X-Tenant-Id')).toBe(false);
        expect(chamadas[1]?.cabecalhos.get('X-Tenant-Id')).toBe(TENANT);
        expect(chamadas[2]?.cabecalhos.get('X-Tenant-Id')).toBe(TENANT);
    });

    it('obtém o token antiforgery imediatamente antes do login e do logout e o envia em X-CSRF-TOKEN', async () => {
        const { cliente, chamadas } = criarCliente([
            json(200, TOKEN),
            json(201, {
                tenantId: TENANT,
                expiresAt: '2026-11-25T07:35:00Z',
                idleTimeoutMinutes: 30,
            }),
            json(200, { ...TOKEN, requestToken: 'token-2' }),
            new Response(null, { status: 204 }),
        ]);

        await cliente.entrar('a@b.c', 'segredo');
        await cliente.sair();

        expect(chamadas.map((c) => `${c.metodo} ${c.url}`)).toEqual([
            'GET /api/v1/antiforgery-token',
            'POST /api/v1/sessions',
            'GET /api/v1/antiforgery-token',
            'DELETE /api/v1/sessions/current',
        ]);
        expect(chamadas[1]?.cabecalhos.get('X-CSRF-TOKEN')).toBe('token-csrf');
        expect(chamadas[3]?.cabecalhos.get('X-CSRF-TOKEN')).toBe('token-2');
        expect(chamadas[0]?.cabecalhos.get('X-Tenant-Id')).toBe(TENANT);
    });

    it.each([
        [401, 'AUTH_INVALID', 'credenciaisInvalidas'],
        [409, 'SESSION_CONFLICT', 'conflitoSessao'],
        [503, 'DEPENDENCY_UNAVAILABLE', 'indisponibilidade'],
        [500, 'INTERNAL_ERROR', 'erroInesperado'],
        [400, 'CSRF_INVALID', 'erroInesperado'],
    ])('login %i %s → categoria %s com traceId', async (status, codigo, categoria) => {
        const { cliente } = criarCliente([json(200, TOKEN), problema(status, codigo)]);

        const erro = await cliente.entrar('a@b.c', 'x').catch((e: unknown) => e);

        expect(erro).toBeInstanceOf(ErroApi);
        expect((erro as ErroApi).categoria).toBe(categoria);
        expect((erro as ErroApi).traceId).toBe(TRACE);
    });

    it('login 429 traz o Retry-After em segundos', async () => {
        const { cliente } = criarCliente([
            json(200, TOKEN),
            problema(429, 'RATE_LIMITED', { 'Retry-After': '120' }),
        ]);

        const erro = (await cliente.entrar('a@b.c', 'x').catch((e: unknown) => e)) as ErroApi;

        expect(erro.categoria).toBe('muitasTentativas');
        expect(erro.retryAfterSegundos).toBe(120);
    });

    it('falha de rede vira indisponibilidade sem retentativa automática', async () => {
        const { cliente, chamadas } = criarCliente([new TypeError('Failed to fetch')]);

        const erro = (await cliente.obterTenant().catch((e: unknown) => e)) as ErroApi;

        expect(erro.categoria).toBe('indisponibilidade');
        expect(chamadas).toHaveLength(1);
    });

    it('erro 503 não é repetido', async () => {
        const { cliente, chamadas } = criarCliente([problema(503, 'DEPENDENCY_UNAVAILABLE')]);

        await expect(cliente.obterContexto()).rejects.toBeInstanceOf(ErroApi);
        expect(chamadas).toHaveLength(1);
    });

    it('403 em /context é a categoria semPermissao e 409 TENANT_UNAVAILABLE avisa o provedor', async () => {
        const { cliente, ouvinte } = criarCliente([
            problema(403, 'TENANT_ACCESS_DENIED'),
            problema(409, 'TENANT_UNAVAILABLE'),
        ]);
        cliente.definirModo('autenticado');

        await expect(cliente.obterContexto()).rejects.toMatchObject({ categoria: 'semPermissao' });
        await expect(cliente.obterContexto()).rejects.toMatchObject({
            categoria: 'empresaIndisponivel',
        });
        expect(ouvinte.aoEmpresaIndisponivel).toHaveBeenCalledTimes(1);
    });

    it('em aba autenticada, GET negado por 401 fica pendente e é repetido uma vez após a restauração', async () => {
        const { cliente, chamadas, ouvinte } = criarCliente([
            problema(401, 'AUTH_REQUIRED'),
            json(200, CONTEXTO),
        ]);
        cliente.definirModo('autenticado');
        let resolvido: unknown = 'pendente';

        const leitura = cliente.obterContexto().then((r) => (resolvido = r));
        await esvaziar();

        expect(resolvido).toBe('pendente');
        expect(ouvinte.aoSessaoEncerrada).toHaveBeenCalledTimes(1);
        expect(cliente.modo).toBe('reautenticando');

        cliente.definirModo('autenticado');
        cliente.repetirPendentes();
        await leitura;

        expect(resolvido).toEqual(CONTEXTO);
        expect(chamadas.map((c) => c.url)).toEqual(['/api/v1/context', '/api/v1/context']);
    });

    it('leitura pendente é rejeitada no descarte e nunca repetida', async () => {
        const { cliente, chamadas } = criarCliente([problema(401, 'AUTH_REQUIRED')]);
        cliente.definirModo('autenticado');

        const leitura = cliente.obterContexto();
        await esvaziar();
        cliente.descartarPendentes();

        await expect(leitura).rejects.toBeInstanceOf(ErroLeituraDescartada);
        cliente.repetirPendentes();
        expect(chamadas).toHaveLength(1);
    });

    it('gravação sintética (POST) negada por 401 falha com ErroGravacaoNaoEnviada e nunca é reenviada', async () => {
        const { cliente, chamadas, ouvinte } = criarCliente([problema(401, 'AUTH_REQUIRED')]);
        cliente.definirModo('autenticado');

        const erro = await cliente
            .requisitar('POST', '/api/v1/modules/teste/gravar', { corpo: { a: 1 } })
            .catch((e: unknown) => e);

        expect(erro).toBeInstanceOf(ErroGravacaoNaoEnviada);
        expect((erro as Error).message).toBe('A ação não foi concluída. Repita após entrar.');
        expect(ouvinte.aoSessaoEncerrada).toHaveBeenCalledTimes(1);

        cliente.definirModo('autenticado');
        cliente.repetirPendentes();
        await esvaziar();
        expect(chamadas.filter((c) => c.metodo === 'POST')).toHaveLength(1);
    });

    it('vários 401 simultâneos disparam uma única transição', async () => {
        const { cliente, ouvinte } = criarCliente([
            problema(401, 'AUTH_REQUIRED'),
            problema(401, 'AUTH_REQUIRED'),
            problema(401, 'AUTH_REQUIRED'),
        ]);
        cliente.definirModo('autenticado');

        void cliente.obterContexto();
        void cliente.obterUsuarioAtual().catch(() => undefined);
        void cliente.requisitar('GET', '/api/v1/modules/teste/eco');
        await esvaziar();

        expect(ouvinte.aoSessaoEncerrada).toHaveBeenCalledTimes(1);
    });

    it('fora de aba autenticada, 401 rejeita com sessaoEncerrada sem fila nem transição', async () => {
        const { cliente, ouvinte } = criarCliente([problema(401, 'AUTH_REQUIRED')]);

        await expect(cliente.obterContexto()).rejects.toMatchObject({
            categoria: 'sessaoEncerrada',
        });
        expect(ouvinte.aoSessaoEncerrada).not.toHaveBeenCalled();
    });

    it('/me e o pedido de sair negados por 401 não entram na fila (o provedor decide)', async () => {
        const { cliente, ouvinte } = criarCliente([
            problema(401, 'AUTH_REQUIRED'),
            json(200, TOKEN),
            problema(401, 'AUTH_REQUIRED'),
        ]);
        cliente.definirModo('autenticado');

        await expect(cliente.obterUsuarioAtual()).rejects.toMatchObject({
            categoria: 'sessaoEncerrada',
        });
        await expect(cliente.sair()).rejects.toMatchObject({ categoria: 'sessaoEncerrada' });
        expect(ouvinte.aoSessaoEncerrada).not.toHaveBeenCalled();
    });

    it('leitura pendente abortada pela Query sai da fila', async () => {
        const { cliente, chamadas } = criarCliente([problema(401, 'AUTH_REQUIRED')]);
        cliente.definirModo('autenticado');
        const controle = new AbortController();

        const leitura = cliente.obterContexto(controle.signal);
        await esvaziar();
        controle.abort();

        await expect(leitura).rejects.toThrow();
        cliente.definirModo('autenticado');
        cliente.repetirPendentes();
        expect(chamadas).toHaveLength(1);
    });
});

describe('ClienteApi — senha provisória e própria conta', () => {
    it('403 PASSWORD_CHANGE_REQUIRED avisa o provedor uma vez por resposta, só em aba com sessão', async () => {
        // Arrange
        const { cliente, ouvinte } = criarCliente([
            problema(403, 'PASSWORD_CHANGE_REQUIRED'),
            problema(403, 'PASSWORD_CHANGE_REQUIRED'),
        ]);
        cliente.definirModo('autenticado');

        // Act
        const comSessao = cliente.obterContexto();
        await expect(comSessao).rejects.toMatchObject({ categoria: 'trocaSenhaExigida' });
        cliente.definirModo('semSessao');
        const semSessao = cliente.obterContexto();

        // Assert
        await expect(semSessao).rejects.toMatchObject({ categoria: 'trocaSenhaExigida' });
        expect(ouvinte.aoTrocaSenhaExigida).toHaveBeenCalledTimes(1);
        expect(ouvinte.aoSessaoEncerrada).not.toHaveBeenCalled();
    });

    it('401 AUTH_PASSWORD_EXPIRED no login é a categoria senhaProvisoriaVencida, sem referência', async () => {
        // Arrange
        const { cliente } = criarCliente([
            json(200, TOKEN),
            problema(401, 'AUTH_PASSWORD_EXPIRED'),
        ]);

        // Act
        const erro = await cliente.entrar('maria@exemplo.com', 'x').catch((e: unknown) => e);

        // Assert
        expect(erro).toBeInstanceOf(ErroApi);
        expect(erro).toMatchObject({ categoria: 'senhaProvisoriaVencida', status: 401 });
        expect(mensagemErro(erro as ErroApi)).toBe(
            'Sua senha provisória venceu. Peça uma nova senha ao administrador da empresa.',
        );
        expect(mostraReferencia(erro as ErroApi)).toBe(false);
    });

    it('400 INPUT_INVALID preserva os erros por campo do Problem Details', async () => {
        // Arrange
        const corpo = {
            type: 'about:blank',
            title: 'Entrada inválida',
            status: 400,
            code: 'INPUT_INVALID',
            traceId: TRACE,
            errors: { newPassword: ['A nova senha deve ter ao menos um símbolo.'] },
        };
        const { cliente } = criarCliente([
            json(200, TOKEN),
            new Response(JSON.stringify(corpo), {
                status: 400,
                headers: { 'Content-Type': 'application/problem+json' },
            }),
        ]);

        // Act
        const erro = await cliente
            .trocarPropriaSenha('Atual#2026abc', 'x')
            .catch((e: unknown) => e);

        // Assert
        expect(erro).toMatchObject({
            categoria: 'entradaInvalida',
            codigo: 'INPUT_INVALID',
            errosCampos: { newPassword: ['A nova senha deve ter ao menos um símbolo.'] },
        });
    });

    it('PATCH /me, PUT /me/theme e PUT /me/password pedem antiforgery antes e enviam o corpo do contrato', async () => {
        // Arrange
        const usuario = { id: 'u', displayName: 'Maria Souza' };
        const { cliente, chamadas, fetchFalso } = criarCliente([
            json(200, TOKEN),
            json(200, usuario),
            json(200, TOKEN),
            new Response(null, { status: 204 }),
            json(200, TOKEN),
            new Response(null, { status: 204 }),
        ]);
        cliente.definirModo('autenticado');

        // Act
        const atualizado = await cliente.atualizarMinhaConta('Maria Souza');
        await cliente.salvarTema('dark');
        await cliente.trocarPropriaSenha('Atual#2026abc', 'Nova#2026abcd');

        // Assert
        expect(atualizado).toEqual(usuario);
        expect(chamadas.map((c) => `${c.metodo} ${c.url}`)).toEqual([
            'GET /api/v1/antiforgery-token',
            'PATCH /api/v1/me',
            'GET /api/v1/antiforgery-token',
            'PUT /api/v1/me/theme',
            'GET /api/v1/antiforgery-token',
            'PUT /api/v1/me/password',
        ]);
        for (const indice of [1, 3, 5]) {
            expect(chamadas[indice]?.cabecalhos.get('X-CSRF-TOKEN')).toBe('token-csrf');
        }
        const corpos = fetchFalso.mock.calls.map(([, init]) => init?.body);
        expect(corpos[1]).toBe(JSON.stringify({ displayName: 'Maria Souza' }));
        expect(corpos[3]).toBe(JSON.stringify({ theme: 'dark' }));
        expect(corpos[5]).toBe(
            JSON.stringify({ currentPassword: 'Atual#2026abc', newPassword: 'Nova#2026abcd' }),
        );
    });

    it('troca de senha com tratarSessao falso: 401 rejeita com sessaoEncerrada, sem fila nem transição', async () => {
        // Arrange
        const { cliente, ouvinte } = criarCliente([
            json(200, TOKEN),
            problema(401, 'AUTH_REQUIRED'),
        ]);
        cliente.definirModo('autenticado');

        // Act
        const erro = await cliente
            .trocarPropriaSenha('Atual#2026abc', 'Nova#2026abcd', { tratarSessao: false })
            .catch((e: unknown) => e);

        // Assert
        expect(erro).toMatchObject({ categoria: 'sessaoEncerrada' });
        expect(ouvinte.aoSessaoEncerrada).not.toHaveBeenCalled();
    });
});

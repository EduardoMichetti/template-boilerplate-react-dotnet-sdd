import { categorizar, ErroApi } from './categoriasErro';
import { ErroGravacaoNaoEnviada } from './ErroGravacaoNaoEnviada';
import type {
    AccountDetail,
    AccountPage,
    AntiforgeryToken,
    CorrectAccountRequest,
    CreateAccountRequest,
    CurrentUser,
    LoginResponse,
    ParametrosListaContas,
    ProblemDetails,
    ProfileCode,
    ProfileList,
    PublicTenant,
    StatusReason,
    TenantContext,
    ThemePreference,
} from './tipos';

/**
 * Comando sobre uma conta (ações de `availableActions`), com os dados que cada rota pede. Senhas
 * só atravessam a chamada: não ficam em estado nem em registro.
 */
export type ComandoConta =
    | { acao: 'correctData'; dados: CorrectAccountRequest }
    | { acao: 'changeProfile'; perfil: ProfileCode }
    | { acao: 'block'; motivo: StatusReason }
    | { acao: 'unblock' }
    | { acao: 'deactivate'; motivo: StatusReason }
    | { acao: 'reactivate'; senha: string }
    | { acao: 'resetPassword'; senha: string }
    | { acao: 'endSessions' };

/** Ordem fixa dos parâmetros da lista na URL: a mesma visão gera sempre o mesmo endereço. */
const ORDEM_PARAMETROS_LISTA = [
    'search',
    'status',
    'profile',
    'lastAccess',
    'sort',
    'page',
] as const;

/** Método, sufixo de `/accounts/{id}` e corpo de cada comando (contrato 2.5.0). */
function rotaComando(comando: ComandoConta): { metodo: string; sufixo: string; corpo?: unknown } {
    switch (comando.acao) {
        case 'correctData':
            return { metodo: 'PATCH', sufixo: '', corpo: comando.dados };
        case 'changeProfile':
            return {
                metodo: 'POST',
                sufixo: '/change-profile',
                corpo: { profile: comando.perfil },
            };
        case 'block':
            return { metodo: 'POST', sufixo: '/block', corpo: { reason: comando.motivo } };
        case 'unblock':
            return { metodo: 'POST', sufixo: '/unblock' };
        case 'deactivate':
            return { metodo: 'POST', sufixo: '/deactivate', corpo: { reason: comando.motivo } };
        case 'reactivate':
            return { metodo: 'POST', sufixo: '/reactivate', corpo: { password: comando.senha } };
        case 'resetPassword':
            return {
                metodo: 'POST',
                sufixo: '/reset-password',
                corpo: { password: comando.senha },
            };
        case 'endSessions':
            return { metodo: 'POST', sufixo: '/end-sessions' };
    }
}

function caminhoConta(id: string): string {
    return `/api/v1/accounts/${encodeURIComponent(id)}`;
}

/**
 * Modo da aba visto pelo transporte: só em `autenticado`/`reautenticando` o 401 `AUTH_REQUIRED`
 * abre a nova entrada; em `semSessao` ele só rejeita a chamada.
 */
export type ModoSessao = 'semSessao' | 'autenticado' | 'reautenticando';

/** Avisos do transporte ao provedor de sessão. */
export interface OuvinteSessao {
    /** Primeiro 401 `AUTH_REQUIRED` de uma aba autenticada: uma única transição por episódio. */
    aoSessaoEncerrada: () => void;
    /** 409 `TENANT_UNAVAILABLE` numa aba com sessão. */
    aoEmpresaIndisponivel: () => void;
    /** 403 `PASSWORD_CHANGE_REQUIRED` numa aba com sessão: a conta precisa trocar a senha. */
    aoTrocaSenhaExigida: () => void;
}

/** Opções de uma chamada. */
export interface OpcoesRequisicao {
    /** Corpo JSON. */
    corpo?: unknown;
    /** Cancelamento (TanStack Query). */
    sinal?: AbortSignal | undefined;
    /** Cabeçalhos extras (ex.: CSRF). */
    cabecalhos?: Record<string, string>;
    /**
     * Falso nas chamadas cujo 401/409 o próprio provedor trata (`/tenant`, `/me`, login, logout,
     * antiforgery): não entram na fila nem disparam transição.
     */
    tratarSessao?: boolean;
    /** Sem `X-Tenant-Id` (só `GET /api/v1/tenant`). */
    semTenant?: boolean;
}

/** Leitura pendente rejeitada porque o estado da aba foi descartado (outra conta, Sair). */
export class ErroLeituraDescartada extends Error {
    constructor() {
        super('Leitura descartada com o estado da aba.');
        this.name = 'ErroLeituraDescartada';
    }
}

interface LeituraPendente {
    executar: () => void;
    rejeitar: (motivo: unknown) => void;
}

const METODOS_SEGUROS = new Set(['GET', 'HEAD']);

/**
 * Transporte da interface sobre `fetch` (ADR 0006 §1): `same-origin`, `X-Tenant-Id`
 * em toda rota exceto `/api/v1/tenant`, Problem Details → categorias de erro da interface, nenhuma
 * retentativa automática. Numa aba autenticada, leituras negadas por 401 ficam pendentes até a
 * nova entrada (repetidas uma vez pela mesma conta, rejeitadas no descarte) e gravações negadas
 * falham com {@link ErroGravacaoNaoEnviada}, nunca reenviadas. Não usa armazenamento do navegador.
 */
export class ClienteApi {
    readonly #fetch: typeof fetch;
    #idTenant: string | null = null;
    #ouvinte: OuvinteSessao | null = null;
    #modo: ModoSessao = 'semSessao';
    readonly #pendentes = new Set<LeituraPendente>();

    constructor(opcoes: { fetch?: typeof fetch } = {}) {
        this.#fetch = opcoes.fetch ?? ((entrada, init) => fetch(entrada, init));
    }

    /** Modo corrente. */
    get modo(): ModoSessao {
        return this.#modo;
    }

    /** Tenant da instalação (de `GET /api/v1/tenant`), enviado em `X-Tenant-Id`. */
    definirTenant(idTenant: string): void {
        this.#idTenant = idTenant;
    }

    /** Ouvinte do provedor de sessão. */
    definirOuvinte(ouvinte: OuvinteSessao | null): void {
        this.#ouvinte = ouvinte;
    }

    /** Modo da aba, comandado pelo provedor de sessão. */
    definirModo(modo: ModoSessao): void {
        this.#modo = modo;
    }

    /** Repete uma vez as leituras pendentes (restauração pela mesma conta). */
    repetirPendentes(): void {
        const leituras = [...this.#pendentes];
        this.#pendentes.clear();
        for (const leitura of leituras) {
            leitura.executar();
        }
    }

    /** Rejeita e esquece as leituras pendentes (descarte do estado da aba). */
    descartarPendentes(): void {
        const leituras = [...this.#pendentes];
        this.#pendentes.clear();
        for (const leitura of leituras) {
            leitura.rejeitar(new ErroLeituraDescartada());
        }
    }

    /** `GET /api/v1/tenant` (anônimo, sem `X-Tenant-Id`). */
    obterTenant(): Promise<PublicTenant> {
        return this.requisitar('GET', '/api/v1/tenant', { semTenant: true, tratarSessao: false });
    }

    /** `GET /api/v1/me` (401/409 tratados pelo provedor). */
    obterUsuarioAtual(): Promise<CurrentUser> {
        return this.requisitar('GET', '/api/v1/me', { tratarSessao: false });
    }

    /** `GET /api/v1/context` (pela TanStack Query; 401 → leitura pendente). */
    obterContexto(sinal?: AbortSignal): Promise<TenantContext> {
        return this.requisitar('GET', '/api/v1/context', { sinal });
    }

    /** Token antiforgery novo, obtido imediatamente antes do login/logout. */
    async #obterTokenCsrf(): Promise<Record<string, string>> {
        const token = await this.requisitar<AntiforgeryToken>('GET', '/api/v1/antiforgery-token', {
            tratarSessao: false,
        });
        return { [token.headerName]: token.requestToken };
    }

    /** Login: `GET antiforgery` → `POST /api/v1/sessions`. Nunca reenviado automaticamente. */
    async entrar(email: string, senha: string): Promise<LoginResponse> {
        const cabecalhos = await this.#obterTokenCsrf();
        return this.requisitar('POST', '/api/v1/sessions', {
            corpo: { email, password: senha },
            cabecalhos,
            tratarSessao: false,
        });
    }

    /** Logout: `GET antiforgery` → `DELETE /api/v1/sessions/current`. */
    async sair(): Promise<void> {
        const cabecalhos = await this.#obterTokenCsrf();
        await this.requisitar<undefined>('DELETE', '/api/v1/sessions/current', {
            cabecalhos,
            tratarSessao: false,
        });
    }

    /** `PATCH /api/v1/me`: corrige o próprio nome e devolve a conta atualizada. */
    async atualizarMinhaConta(nomeExibicao: string): Promise<CurrentUser> {
        const cabecalhos = await this.#obterTokenCsrf();
        return this.requisitar('PATCH', '/api/v1/me', {
            corpo: { displayName: nomeExibicao },
            cabecalhos,
        });
    }

    /** `PUT /api/v1/me/theme`: grava a preferência de tema da conta. */
    async salvarTema(tema: ThemePreference): Promise<void> {
        const cabecalhos = await this.#obterTokenCsrf();
        await this.requisitar<undefined>('PUT', '/api/v1/me/theme', {
            corpo: { theme: tema },
            cabecalhos,
        });
    }

    /**
     * `PUT /api/v1/me/password`: troca a própria senha; o cookie da sessão nova vem na resposta.
     * Na troca obrigatória, `tratarSessao: false` deixa o 401 para o provedor.
     */
    async trocarPropriaSenha(
        senhaAtual: string,
        novaSenha: string,
        opcoes: { tratarSessao?: boolean } = {},
    ): Promise<void> {
        const cabecalhos = await this.#obterTokenCsrf();
        await this.requisitar<undefined>('PUT', '/api/v1/me/password', {
            corpo: { currentPassword: senhaAtual, newPassword: novaSenha },
            cabecalhos,
            tratarSessao: opcoes.tratarSessao ?? true,
        });
    }

    /** `GET /api/v1/profiles`: perfis do catálogo, com `assignable` para a conta autenticada. */
    listarPerfis(sinal?: AbortSignal): Promise<ProfileList> {
        return this.requisitar('GET', '/api/v1/profiles', { sinal });
    }

    /** `GET /api/v1/accounts`: uma página da lista, com os parâmetros em ordem fixa. */
    listarContas(parametros: ParametrosListaContas, sinal?: AbortSignal): Promise<AccountPage> {
        const consulta = new URLSearchParams();
        for (const chave of ORDEM_PARAMETROS_LISTA) {
            const valor = parametros[chave];
            if (valor !== undefined) {
                consulta.set(chave, String(valor));
            }
        }
        const texto = consulta.toString();
        return this.requisitar('GET', `/api/v1/accounts${texto === '' ? '' : `?${texto}`}`, {
            sinal,
        });
    }

    /** `GET /api/v1/accounts/{id}`: detalhe com `availableActions`. */
    obterConta(id: string, sinal?: AbortSignal): Promise<AccountDetail> {
        return this.requisitar('GET', caminhoConta(id), { sinal });
    }

    /** `POST /api/v1/accounts`: cria a conta com senha provisória e devolve o detalhe. */
    async criarConta(requisicao: CreateAccountRequest): Promise<AccountDetail> {
        const cabecalhos = await this.#obterTokenCsrf();
        return this.requisitar('POST', '/api/v1/accounts', { corpo: requisicao, cabecalhos });
    }

    /** Correção ou comando sobre a conta; devolve o detalhe atualizado. Nunca reenviado. */
    async comandarConta(id: string, comando: ComandoConta): Promise<AccountDetail> {
        const { metodo, sufixo, corpo } = rotaComando(comando);
        const cabecalhos = await this.#obterTokenCsrf();
        return this.requisitar(metodo, `${caminhoConta(id)}${sufixo}`, {
            ...(corpo === undefined ? {} : { corpo }),
            cabecalhos,
        });
    }

    /** Chamada genérica (rotas da fundação e de módulos). */
    requisitar<T>(metodo: string, caminho: string, opcoes: OpcoesRequisicao = {}): Promise<T> {
        return new Promise<T>((resolver, rejeitar) => {
            const tentar = (): void => {
                this.#executar<T>(metodo, caminho, opcoes).then(resolver, (erro: unknown) => {
                    this.#tratarFalha(erro, metodo, opcoes, tentar, rejeitar);
                });
            };
            tentar();
        });
    }

    #tratarFalha(
        erro: unknown,
        metodo: string,
        opcoes: OpcoesRequisicao,
        tentar: () => void,
        rejeitar: (motivo: unknown) => void,
    ): void {
        const comSessao = opcoes.tratarSessao !== false && this.#modo !== 'semSessao';
        if (!(erro instanceof ErroApi) || !comSessao) {
            rejeitar(erro);
            return;
        }

        if (erro.categoria === 'empresaIndisponivel') {
            this.#ouvinte?.aoEmpresaIndisponivel();
            rejeitar(erro);
            return;
        }

        if (erro.categoria === 'trocaSenhaExigida') {
            this.#ouvinte?.aoTrocaSenhaExigida();
            rejeitar(erro);
            return;
        }

        if (erro.categoria !== 'sessaoEncerrada') {
            rejeitar(erro);
            return;
        }

        if (METODOS_SEGUROS.has(metodo.toUpperCase())) {
            this.#enfileirar(tentar, rejeitar, opcoes.sinal);
        } else {
            rejeitar(new ErroGravacaoNaoEnviada());
        }

        if (this.#modo === 'autenticado') {
            this.#modo = 'reautenticando';
            this.#ouvinte?.aoSessaoEncerrada();
        }
    }

    #enfileirar(
        tentar: () => void,
        rejeitar: (motivo: unknown) => void,
        sinal: AbortSignal | undefined,
    ): void {
        const leitura: LeituraPendente = { executar: tentar, rejeitar };
        this.#pendentes.add(leitura);
        sinal?.addEventListener(
            'abort',
            () => {
                if (this.#pendentes.delete(leitura)) {
                    rejeitar(sinal.reason);
                }
            },
            { once: true },
        );
    }

    async #executar<T>(metodo: string, caminho: string, opcoes: OpcoesRequisicao): Promise<T> {
        const cabecalhos = new Headers({ Accept: 'application/json', ...opcoes.cabecalhos });
        if (opcoes.semTenant !== true && this.#idTenant !== null) {
            cabecalhos.set('X-Tenant-Id', this.#idTenant);
        }
        const init: RequestInit = {
            method: metodo,
            headers: cabecalhos,
            credentials: 'same-origin',
        };
        if (opcoes.corpo !== undefined) {
            cabecalhos.set('Content-Type', 'application/json');
            init.body = JSON.stringify(opcoes.corpo);
        }
        if (opcoes.sinal !== undefined) {
            init.signal = opcoes.sinal;
        }

        let resposta: Response;
        try {
            resposta = await this.#fetch(caminho, init);
        } catch (erro) {
            if (opcoes.sinal?.aborted === true) {
                throw erro;
            }
            throw new ErroApi({ categoria: 'indisponibilidade' });
        }

        if (!resposta.ok) {
            const problema = await lerProblema(resposta);
            throw new ErroApi({
                categoria: categorizar(resposta.status, problema),
                status: resposta.status,
                codigo: problema?.code,
                traceId: problema?.traceId,
                retryAfterSegundos: lerRetryAfter(resposta),
                errosCampos: problema?.errors,
            });
        }

        if (resposta.status === 204) {
            return undefined as T;
        }
        return (await resposta.json()) as T;
    }
}

async function lerProblema(resposta: Response): Promise<ProblemDetails | null> {
    if (!(resposta.headers.get('Content-Type') ?? '').includes('json')) {
        return null;
    }
    try {
        const corpo = (await resposta.json()) as Partial<ProblemDetails> | null;
        return corpo !== null && typeof corpo.code === 'string' ? (corpo as ProblemDetails) : null;
    } catch {
        return null;
    }
}

function lerRetryAfter(resposta: Response): number | undefined {
    const valor = resposta.headers.get('Retry-After');
    if (valor === null || !/^\d+$/.test(valor)) {
        return undefined;
    }
    return Number(valor);
}

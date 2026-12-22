/**
 * Tipos do contrato HTTP — contrato 2.5.0 (`info.version` de
 * `specs/001-fullstack-foundation/contracts/openapi.json`).
 *
 * Arquivo gerado: não editar. Regenere com `npm run tipos:gerar`
 * (`scripts/gerar-tipos-contrato.mjs`). Só `src/api/tipos.ts` importa este arquivo.
 */

/** Formato: `uuid`. */
export type NonEmptyUuid = string;

export interface AntiforgeryToken {
    requestToken: string;
    headerName: 'X-CSRF-TOKEN';
}

export interface LoginRequest {
    /** Formato: `email`. */
    email: string;
    /** Formato: `password`. */
    password: string;
}

export interface LoginResponse {
    tenantId: NonEmptyUuid;
    /**
     * Teto absoluto da sessão emitida (UTC); nunca estendido pelo uso.
     *
     * Formato: `date-time`.
     */
    expiresAt: string;
    /** Janela de inatividade fixada na emissão: a sessão expira após esse tempo sem requisição autenticada aceita, ou no teto, o que ocorrer primeiro. */
    idleTimeoutMinutes: number;
}

export interface CurrentUser {
    id: NonEmptyUuid;
    tenantId: NonEmptyUuid;
    /** Formato: `email`. */
    email: string;
    displayName: string;
    /**
     * Teto absoluto da sessão corrente (UTC).
     *
     * Formato: `date-time`.
     */
    sessionExpiresAt: string;
    /** Janela de inatividade da sessão corrente, em minutos. */
    sessionIdleTimeoutMinutes: number;
    profile: ProfileSummary;
    themePreference: ThemePreference;
    passwordStatus: PasswordStatus;
}

export interface TenantSummary {
    id: NonEmptyUuid;
    displayName: string;
}

export interface TenantContext {
    user: CurrentUser;
    tenant: TenantSummary;
    /** Permissões efetivas do perfil da conta, calculadas a partir da declaração em código a cada operação e restritas ao catálogo efetivo (fundação + módulos compostos), ordenadas por código (L5, D57). */
    permissions: string[];
    applicationVersion: string;
    /** Módulos compostos no produto, ordenados por id; sempre presente (lista vazia sem módulos). Adicionado na 2.3.0. */
    modules: ComposedModule[];
    /** Mesma lista de permissions, ordenada por code, com a descrição pt-BR declarada em código (D34); sempre presente. A interface usa somente este campo para exibir permissões. Adicionado na 2.3.0. */
    permissionDetails: PermissionDetail[];
}

export interface ComposedModule {
    id: string;
    contracts: {
        id: string;
        majorVersion: number;
    }[];
}

export interface PermissionDetail {
    code: string;
    /** Descrição pt-BR, sem espaços nas pontas nem caracteres de controle. */
    description: string;
}

export interface ProblemDetails {
    /**
     * URI estável, inclusive URN, do tipo de problema.
     *
     * Formato: `uri`.
     */
    type: string;
    title: string;
    status: number;
    detail?: string;
    instance?: string;
    /** Catálogo de plataforma (ADR 0003): estável, nunca reaproveitado nem com significado alterado. As rotas deste contrato emitem somente estes valores. Módulos de negócio estendem com códigos <MODULO>_<REGRA> em português, padrão ^[A-Z][A-Z0-9_]+$, declarados no próprio contrato com status 403/404/409/422. L5: PASSWORD_CHANGE_REQUIRED (403) e AUTH_PASSWORD_EXPIRED (401) entram no catálogo de plataforma; as rotas de contas e da própria conta emitem também os códigos CONTA_* declarados em cada operação. */
    code: 'INPUT_INVALID' | 'CSRF_INVALID' | 'AUTH_INVALID' | 'AUTH_REQUIRED' | 'TENANT_REQUIRED' | 'TENANT_ACCESS_DENIED' | 'TENANT_UNAVAILABLE' | 'SESSION_CONFLICT' | 'NOT_FOUND' | 'DEPENDENCY_UNAVAILABLE' | 'RATE_LIMITED' | 'INTERNAL_ERROR' | 'PASSWORD_CHANGE_REQUIRED' | 'AUTH_PASSWORD_EXPIRED';
    traceId: string;
    /** Somente em 400 INPUT_INVALID. Chave: caminho do campo com nomes JSON em camelCase, sem prefixo $. (ex.: tarefas[0].emailResponsavel), tanto para desserialização quanto para validação; erro do corpo inteiro (JSON malformado, vazio ou raiz incompatível) usa a chave "$" (G17). Mensagens em pt-BR, sem ecoar o valor recebido. */
    errors?: Record<string, string[]>;
}

export interface PublicTenant {
    id: NonEmptyUuid;
    displayName: string;
    /** 32 hexadecimais minúsculos (hash de conteúdo do build da interface servida) ou sem-interface quando não há build (somente Development/Testes). */
    buildId: string;
}

export interface Liveness {
    status: 'alive';
}

export interface Readiness {
    status: 'ready';
}

export interface UpdateCurrentUserRequest {
    /** Sem espaços nas pontas. */
    displayName: string;
}

export interface ThemePreferenceRequest {
    theme: ThemePreference;
}

export interface ChangeOwnPasswordRequest {
    /** Formato: `password`. */
    currentPassword: string;
    /**
     * Política FR-042, diferente da atual.
     *
     * Formato: `password`.
     */
    newPassword: string;
}

export interface ProfileList {
    /** Ordem de declaração em código. */
    items: Profile[];
}

export interface ProfileSummary {
    code: ProfileCode;
    /** Nome pt-BR. */
    name: string;
}

/** Preferência de tema da conta (FR-061). */
export type ThemePreference = 'system' | 'light' | 'dark';

/** Situação da senha (FR-057), calculada no instante do servidor. */
export type PasswordStatus = 'definitive' | 'provisional' | 'provisionalExpired';

export interface Profile {
    code: ProfileCode;
    name: string;
    /** Permissões efetivas do perfil, ordenadas por code. */
    permissions: PermissionDetail[];
    /** Falso quando o perfil contém permissão que a conta autenticada não tem (FR-039). */
    assignable: boolean;
}

/** Código estável do perfil (D57). Fundação: administrador, usuario. */
export type ProfileCode = string;

/** Situação exibida: desativada prevalece sobre bloqueada (FR-046). */
export type AccountStatus = 'active' | 'blocked' | 'deactivated';

/** Motivo de bloqueio ou desativação (lista fixa em código): desligamento, afastamento, suspeita de uso indevido, outro. */
export type StatusReason = 'dismissal' | 'leave' | 'suspectedMisuse' | 'other';

/** recorded: lastAccessAt presente; never: nunca entrou; unknown: conta anterior à L5 sem entrada desde a migração ("sem registro"). */
export type LastAccessState = 'recorded' | 'never' | 'unknown';

export type AccountAction = 'correctData' | 'changeProfile' | 'block' | 'unblock' | 'deactivate' | 'reactivate' | 'resetPassword' | 'endSessions';

export interface AccountSummary {
    id: NonEmptyUuid;
    /** Sem espaços nas pontas. */
    displayName: string;
    /** Formato: `email`. */
    email: string;
    profile: ProfileSummary;
    status: AccountStatus;
    /**
     * Presente só com bloqueio temporário por tentativas vigente.
     *
     * Formato: `date-time`.
     */
    temporaryBlockUntil?: string;
    isSupport: boolean;
    passwordStatus: PasswordStatus;
    /** Formato: `date-time`. */
    createdAt: string;
    /**
     * Presente só com lastAccessState = recorded.
     *
     * Formato: `date-time`.
     */
    lastAccessAt?: string;
    lastAccessState: LastAccessState;
}

export interface AccountDetail {
    id: NonEmptyUuid;
    /** Sem espaços nas pontas. */
    displayName: string;
    /** Formato: `email`. */
    email: string;
    profile: ProfileSummary;
    status: AccountStatus;
    /**
     * Presente só com bloqueio temporário por tentativas vigente.
     *
     * Formato: `date-time`.
     */
    temporaryBlockUntil?: string;
    isSupport: boolean;
    passwordStatus: PasswordStatus;
    /** Formato: `date-time`. */
    createdAt: string;
    /**
     * Presente só com lastAccessState = recorded.
     *
     * Formato: `date-time`.
     */
    lastAccessAt?: string;
    lastAccessState: LastAccessState;
    /** Bloqueio administrativo vigente (pode coexistir com desativação). */
    administrativeBlock: boolean;
    /** Motivo do bloqueio administrativo; ausente quando definido pelo procedimento restrito. */
    blockReason?: StatusReason;
    /** Motivo da desativação; ausente quando definido pelo procedimento restrito. */
    deactivationReason?: StatusReason;
    /** Já trocou a senha provisória da criação (contas anteriores à L5: true). */
    firstAccessCompleted: boolean;
    /**
     * Presente com senha provisória (vigente ou vencida).
     *
     * Formato: `date-time`.
     */
    provisionalPasswordExpiresAt?: string;
    /** Formato: `date-time`. */
    updatedAt?: string;
    /** Ações que o servidor aceitaria agora para a conta autenticada (permissão, própria conta, suporte, situação, escalada). Apresentação: não substitui a verificação da ação. */
    availableActions: AccountAction[];
}

export interface AccountPage {
    items: AccountSummary[];
    page: number;
    pageSize: number;
    totalItems: number;
    /** Página além da última devolve items vazio com os totais. */
    totalPages: number;
}

export interface CreateAccountRequest {
    /** Sem espaços nas pontas. */
    displayName: string;
    /** Formato: `email`. */
    email: string;
    profile: ProfileCode;
    /**
     * Política FR-042 (12–128, maiúscula, minúscula, dígito e símbolo). Fica provisória por 7 dias.
     *
     * Formato: `password`.
     */
    password: string;
}

/** Só enquanto firstAccessCompleted = false (FR-044). */
export interface CorrectAccountRequest {
    /** Sem espaços nas pontas. */
    displayName?: string;
    /** Formato: `email`. */
    email?: string;
}

export interface ChangeProfileRequest {
    profile: ProfileCode;
}

export interface StatusChangeRequest {
    reason: StatusReason;
}

export interface ProvisionalPasswordRequest {
    /**
     * Senha provisória nova (FR-042, FR-057).
     *
     * Formato: `password`.
     */
    password: string;
}

/**
 * Tipos das operações usadas pela interface. Os esquemas vêm de `contrato.gen.ts`, gerado a
 * partir de `specs/001-fullstack-foundation/contracts/openapi.json` por
 * `scripts/gerar-tipos-contrato.mjs` (ADR 0006 §2): a cada promoção do contrato, rode
 * `npm run tipos:gerar`; o `tipos:verificar` do CI acusa o arquivo desatualizado.
 *
 * Este é o único arquivo que importa `contrato.gen.ts` (lint). Aqui ficam só os apelidos e os
 * tipos derivados que a interface usa e o contrato não nomeia.
 */
import type { AccountStatus, ComposedModule, ProblemDetails, ProfileCode } from './contrato.gen';

export type {
    AccountAction,
    AccountDetail,
    AccountPage,
    AccountStatus,
    AccountSummary,
    AntiforgeryToken,
    ChangeOwnPasswordRequest,
    ChangeProfileRequest,
    ComposedModule,
    CorrectAccountRequest,
    CreateAccountRequest,
    CurrentUser,
    LastAccessState,
    LoginRequest,
    LoginResponse,
    PasswordStatus,
    PermissionDetail,
    ProblemDetails,
    Profile,
    ProfileCode,
    ProfileList,
    ProfileSummary,
    ProvisionalPasswordRequest,
    PublicTenant,
    StatusChangeRequest,
    StatusReason,
    TenantContext,
    TenantSummary,
    ThemePreference,
    ThemePreferenceRequest,
    UpdateCurrentUserRequest,
} from './contrato.gen';

/** Contrato publicado por um módulo composto (item inline de `ComposedModule.contracts`). */
export type ComposedModuleContract = ComposedModule['contracts'][number];

/** Códigos de `ProblemDetails.code`. */
export type CodigoProblema = ProblemDetails['code'];

/**
 * Parâmetros de `GET /api/v1/accounts` (`listAccounts`), com os nomes e valores do contrato. O
 * contrato os declara na operação, sem esquema nomeado. Ausente = padrão do servidor.
 */
export interface ParametrosListaContas {
    search?: string | undefined;
    status?: AccountStatus | undefined;
    profile?: ProfileCode | undefined;
    lastAccess?: 'never' | 'over30' | 'over90' | undefined;
    sort?: 'name' | 'lastAccess' | undefined;
    page?: number | undefined;
}

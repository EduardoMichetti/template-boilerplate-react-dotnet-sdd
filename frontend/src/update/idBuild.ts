/** `buildId` embutido no bundle pelo plugin de `scripts/plugin-id-build.ts`. */
export const ID_BUILD_EMBUTIDO: string = __ID_BUILD__;

/**
 * Indica nova versão: `buildId` devolvido por `GET /api/v1/tenant` diferente do embutido
 *. Em desenvolvimento (`vite dev`) não compara.
 */
export function haNovaVersao(
    buildIdServidor: string,
    emDesenvolvimento: boolean = import.meta.env.DEV,
): boolean {
    if (emDesenvolvimento) {
        return false;
    }
    return buildIdServidor !== ID_BUILD_EMBUTIDO;
}

import type { ThemePreference } from '../api/tipos';

const VALORES: Record<ThemePreference, string | null> = {
    light: 'claro',
    dark: 'escuro',
    system: null,
};

/**
 * Aplica a preferência de tema da conta no `<html>`: `light`/`dark` gravam `data-tema`
 * (`claro`/`escuro`); `system` remove o atributo, e o `@media (prefers-color-scheme)` de
 * `styles/app.css` assume, acompanhando o sistema sem script. Nada vai ao armazenamento.
 */
export function aplicarTema(preferencia: ThemePreference): void {
    const valor = VALORES[preferencia];
    if (valor === null) {
        document.documentElement.removeAttribute('data-tema');
    } else {
        document.documentElement.setAttribute('data-tema', valor);
    }
}

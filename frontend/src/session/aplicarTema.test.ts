import { afterEach, describe, expect, it } from 'vitest';
import { aplicarTema } from './aplicarTema';

const raiz = (): HTMLElement => document.documentElement;

describe('aplicarTema', () => {
    afterEach(() => {
        raiz().removeAttribute('data-tema');
    });

    it.each([
        ['light', 'claro'],
        ['dark', 'escuro'],
    ] as const)('"%s" grava data-tema="%s" no <html>', (preferencia, valor) => {
        // Arrange
        raiz().removeAttribute('data-tema');

        // Act
        aplicarTema(preferencia);

        // Assert
        expect(raiz().getAttribute('data-tema')).toBe(valor);
    });

    it('"system" remove o atributo: o CSS segue o esquema do sistema', () => {
        // Arrange
        aplicarTema('dark');

        // Act
        aplicarTema('system');

        // Assert
        expect(raiz().hasAttribute('data-tema')).toBe(false);
    });
});

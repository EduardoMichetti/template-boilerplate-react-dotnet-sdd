// @vitest-environment node
// Paleta E2: contraste WCAG 2.2 AA dos pares de tokens nos dois temas, lido do
// próprio `app.css`, e os dois blocos escuros (`@media` e `data-tema='escuro'`) iguais.
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const CSS = readFileSync(fileURLToPath(new URL('./app.css', import.meta.url)), 'utf8');

/** Declarações `--cor-*` do primeiro bloco que começa em `seletor`. */
function tokens(seletor: string): Map<string, string> {
    const inicio = CSS.indexOf(`${seletor} {`);
    if (inicio < 0) {
        throw new Error(`Bloco ausente: ${seletor}`);
    }
    const corpo = CSS.slice(inicio, CSS.indexOf('}', inicio));
    return new Map(
        [...corpo.matchAll(/--cor-([a-z0-9-]+):\s*(#[0-9a-f]{6});/g)].map(
            ([, nome, valor]) => [nome ?? '', valor ?? ''] as const,
        ),
    );
}

function luminancia(hex: string): number {
    const canais = [1, 3, 5].map((i) => Number.parseInt(hex.slice(i, i + 2), 16) / 255);
    const [r = 0, g = 0, b = 0] = canais.map((c) =>
        c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4,
    );
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

function contraste(a: string, b: string): number {
    const [maior, menor] = [luminancia(a), luminancia(b)].sort((x, y) => y - x);
    return ((maior ?? 0) + 0.05) / ((menor ?? 0) + 0.05);
}

const CLARO = tokens(':root');
const ESCURO_SISTEMA = tokens(":root:not([data-tema='claro'])");
const ESCURO_CONTA = tokens(":root[data-tema='escuro']");

/** Texto sobre fundo: mínimo 4,5 (WCAG 1.4.3). */
const PARES_TEXTO: readonly (readonly [string, string])[] = [
    ['texto', 'fundo'],
    ['texto', 'superficie'],
    ['texto', 'superficie-2'],
    ['texto', 'superficie-hover'],
    ['texto-nav', 'nav-hover'],
    ['texto-suave', 'fundo'],
    ['texto-suave', 'superficie'],
    ['texto-suave', 'superficie-2'],
    ['desabilitado', 'superficie-2'],
    ['texto-sobre-primaria', 'primaria'],
    ['texto-sobre-primaria', 'primaria-hover'],
    ['link', 'fundo'],
    ['link', 'superficie'],
    ['link-hover', 'superficie'],
    ['nav-ativo-texto', 'nav-ativo'],
    ['texto-inverso', 'inverso'],
    ['perigo', 'perigo-fundo'],
    ['perigo-texto', 'superficie'],
    ['perigo-texto', 'fundo'],
    ['sucesso', 'sucesso-fundo'],
    ['aviso', 'aviso-fundo'],
    ['info', 'info-fundo'],
];

/** Borda de campo e foco: mínimo 3 (WCAG 1.4.11). */
const PARES_NAO_TEXTO: readonly (readonly [string, string])[] = [
    ['borda-campo', 'superficie'],
    ['borda-campo', 'fundo'],
    ['foco', 'fundo'],
    ['foco', 'superficie'],
];

describe('paleta E2', () => {
    it('os dois blocos escuros têm os mesmos tokens e valores, e cobrem todos os do claro', () => {
        // Arrange / Act
        const nomesClaro = [...CLARO.keys()].sort();

        // Assert
        expect(nomesClaro.length).toBeGreaterThan(30);
        expect([...ESCURO_SISTEMA.entries()]).toEqual([...ESCURO_CONTA.entries()]);
        expect([...ESCURO_SISTEMA.keys()].sort()).toEqual(nomesClaro);
    });

    it.each([
        ['claro', CLARO],
        ['escuro', ESCURO_CONTA],
    ] as const)('tema %s: texto ≥ 4,5 e borda de campo/foco ≥ 3', (_tema, paleta) => {
        // Arrange
        const valor = (nome: string): string => {
            const hex = paleta.get(nome);
            if (hex === undefined) {
                throw new Error(`Token ausente: ${nome}`);
            }
            return hex;
        };

        // Act
        const abaixo = [
            ...PARES_TEXTO.map(([a, b]) => [a, b, contraste(valor(a), valor(b)), 4.5] as const),
            ...PARES_NAO_TEXTO.map(([a, b]) => [a, b, contraste(valor(a), valor(b)), 3] as const),
        ].filter(([, , razao, minimo]) => razao < minimo);

        // Assert
        expect(abaixo).toEqual([]);
    });

    it('valores da tabela de tokens conferem (amostra dos dois temas)', () => {
        // Arrange / Act / Assert
        expect(CLARO.get('fundo')).toBe('#f4f5f3');
        expect(CLARO.get('primaria')).toBe('#24497a');
        expect(ESCURO_CONTA.get('fundo')).toBe('#121519');
        expect(ESCURO_CONTA.get('primaria')).toBe('#a3bfe6');
        expect(contraste('#1b1f24', '#f4f5f3')).toBeCloseTo(15.14, 1);
        expect(contraste('#e7e9ea', '#121519')).toBeCloseTo(15.03, 1);
    });
});

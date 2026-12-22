import type { Browser, Page } from '@playwright/test';
import { simularIndisponivel } from './support/falhasApi';
import { ambiente, entrarAteContexto, expect, test, verificarAxe } from './support/fixtures';

/**
 * Tema claro e escuro. Conta "Pessoa Tema"; cada
 * teste define a preferência de que precisa. Sem script inline: a CSP é conferida pelas guardas.
 */

type Rotulo = 'Sistema' | 'Claro' | 'Escuro';
const VALORES: Record<Rotulo, string> = { Sistema: 'system', Claro: 'light', Escuro: 'dark' };

/** Cores de `--cor-texto` como o navegador as calcula. */
const TEXTO_CLARO = 'rgb(27, 31, 36)';
const TEXTO_ESCURO = 'rgb(231, 233, 234)';
const FUNDO_CLARO = 'rgb(244, 245, 243)';
const FUNDO_ESCURO = 'rgb(18, 21, 25)';

function seletorTema(pagina: Page) {
    return pagina.getByRole('banner').getByLabel('Tema');
}

/** Grava a preferência pelo seletor (só quando muda) e espera o `PUT /me/theme`. */
async function definirPreferencia(pagina: Page, rotulo: Rotulo): Promise<void> {
    const seletor = seletorTema(pagina);
    if ((await seletor.inputValue()) === VALORES[rotulo]) {
        return;
    }
    const gravacao = pagina.waitForResponse(
        (resposta) =>
            resposta.request().method() === 'PUT' &&
            new URL(resposta.url()).pathname === '/api/v1/me/theme',
    );
    await seletor.selectOption({ label: rotulo });
    expect((await gravacao).status()).toBe(204);
}

async function corTexto(pagina: Page): Promise<string> {
    return pagina.locator('main').evaluate((main) => getComputedStyle(main).color);
}

async function fundoDocumento(pagina: Page): Promise<string> {
    return pagina.evaluate(() => getComputedStyle(document.documentElement).backgroundColor);
}

/** Registra `data-tema` e a cor do `<main>` no primeiro quadro em que o cabeçalho aparece. */
async function vigiarPrimeiroQuadro(pagina: Page): Promise<void> {
    await pagina.addInitScript(() => {
        const registro = window as unknown as {
            primeiroQuadro?: { tema: string | null; cor: string };
        };
        const observador = new MutationObserver(() => {
            const main = document.querySelector('main');
            if (registro.primeiroQuadro === undefined && document.querySelector('header') && main) {
                registro.primeiroQuadro = {
                    tema: document.documentElement.getAttribute('data-tema'),
                    cor: getComputedStyle(main).color,
                };
                observador.disconnect();
            }
        });
        observador.observe(document, { childList: true, subtree: true });
    });
}

async function primeiroQuadro(pagina: Page): Promise<{ tema: string | null; cor: string }> {
    await expect(pagina.getByRole('banner')).toBeVisible();
    return pagina.evaluate(
        () =>
            (window as unknown as { primeiroQuadro: { tema: string | null; cor: string } })
                .primeiroQuadro,
    );
}

async function novaPagina(browser: Browser, esquema: 'light' | 'dark') {
    const contexto = await browser.newContext({ colorScheme: esquema });
    return { contexto, pagina: await contexto.newPage() };
}

test.describe('sistema escuro sem sessão', () => {
    test.use({ colorScheme: 'dark' });

    test('entrada segue o sistema (escura) e não tem seletor de tema', async ({ page }) => {
        await page.goto('/entrar');
        await expect(page.getByRole('heading', { name: 'Entrar', level: 1 })).toBeVisible();
        await expect(page.getByLabel('Tema')).toHaveCount(0);
        expect(await fundoDocumento(page)).toBe(FUNDO_ESCURO);
        expect(await page.evaluate(() => document.documentElement.hasAttribute('data-tema'))).toBe(
            false,
        );
        await verificarAxe(page, 'entrada (escuro)');
    });
});

test('"Sistema" acompanha o esquema sem recarregar; "Claro" muda na hora e vence o sistema', async ({
    page,
}) => {
    await entrarAteContexto(page, ambiente().contas.tema);
    await definirPreferencia(page, 'Sistema');
    expect(await corTexto(page)).toBe(TEXTO_CLARO);

    await page.emulateMedia({ colorScheme: 'dark' });
    await expect.poll(() => corTexto(page)).toBe(TEXTO_ESCURO);
    await verificarAxe(page, 'contexto (escuro)');

    await definirPreferencia(page, 'Claro');
    await expect(page.locator('html')).toHaveAttribute('data-tema', 'claro');
    expect(await corTexto(page)).toBe(TEXTO_CLARO);
    expect(await fundoDocumento(page)).toBe(FUNDO_CLARO);
});

test('sistema escuro e conta "Claro": outro navegador e a recarga já mostram o claro no primeiro quadro', async ({
    page,
    browser,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.tema);
    await definirPreferencia(page, 'Claro');

    const { contexto, pagina } = await novaPagina(browser, 'dark');
    await vigiarPrimeiroQuadro(pagina);
    await entrarAteContexto(pagina, contas.tema);
    expect(await primeiroQuadro(pagina)).toEqual({ tema: 'claro', cor: TEXTO_CLARO });

    await pagina.reload();
    expect(await primeiroQuadro(pagina)).toEqual({ tema: 'claro', cor: TEXTO_CLARO });
    expect(await fundoDocumento(pagina)).toBe(FUNDO_CLARO);
    await contexto.close();
});

test('falha ao salvar o tema → volta ao anterior com aviso', async ({ page }) => {
    await entrarAteContexto(page, ambiente().contas.tema);
    await definirPreferencia(page, 'Claro');

    const falha = await simularIndisponivel(page, 'PUT /api/v1/me/theme');
    await seletorTema(page).selectOption({ label: 'Escuro' });
    await expect(page.getByRole('alert')).toHaveText(
        'Não foi possível salvar o tema. Tente de novo.',
    );
    await expect(seletorTema(page)).toHaveValue('light');
    await expect(page.locator('html')).toHaveAttribute('data-tema', 'claro');
    expect(falha.respondidas).toBe(1);
    await falha.limpar();
});

for (const esquema of ['light', 'dark'] as const) {
    test(`axe com o esquema ${esquema === 'light' ? 'claro' : 'escuro'}: entrada, contexto, minha conta, troca de senha e página não encontrada`, async ({
        browser,
    }) => {
        const { contexto, pagina } = await novaPagina(browser, esquema);
        await pagina.goto('/entrar');
        await verificarAxe(pagina, `entrada (${esquema})`);
        await entrarAteContexto(pagina, ambiente().contas.tema);
        await definirPreferencia(pagina, 'Sistema');
        await verificarAxe(pagina, `contexto (${esquema})`);
        await pagina.goto('/minha-conta');
        await expect(pagina.getByRole('heading', { name: 'Minha conta', level: 1 })).toBeVisible();
        await verificarAxe(pagina, `minha conta (${esquema})`);
        await pagina.goto('/minha-conta/senha');
        await expect(
            pagina.getByRole('heading', { name: 'Trocar minha senha', level: 1 }),
        ).toBeVisible();
        await verificarAxe(pagina, `trocar minha senha (${esquema})`);
        await pagina.goto('/nao-existe');
        await expect(pagina.getByRole('heading', { level: 1 })).toBeVisible();
        await verificarAxe(pagina, `página não encontrada (${esquema})`);
        await contexto.close();
    });
}

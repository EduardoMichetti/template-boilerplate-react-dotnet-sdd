import type { Page } from '@playwright/test';
import { abrirAcoes, abrirDetalhePelaBusca, acoesDoDialogo } from './support/contas';
import { ambiente, entrarAteContexto, expect, test, verificarAxe } from './support/fixtures';

/**
 * Responsivo e acessibilidade das telas, incluindo o diálogo de ações. Larguras de referência: 320 px (celular) e 1280 px (computador). O administrador do
 * cliente vê todas as telas; as contas A e B dão conteúdo à lista e ao detalhe.
 */

const ESTREITA = { width: 320, height: 800 };
const LARGA = { width: 1280, height: 800 };

interface Tela {
    nome: string;
    abrir: (pagina: Page) => Promise<void>;
}

function telas(): Tela[] {
    const { contas } = ambiente();
    const titulo = (pagina: Page, nome: string) =>
        expect(pagina.getByRole('heading', { name: nome, level: 1 })).toBeVisible();
    return [
        {
            nome: 'Meu acesso',
            abrir: async (pagina) => {
                await pagina.goto('/contexto');
                await titulo(pagina, 'Meu acesso');
                await expect(pagina.getByRole('heading', { name: 'Permissões' })).toBeVisible();
            },
        },
        {
            nome: 'Contas',
            abrir: async (pagina) => {
                await pagina.goto('/contas');
                await titulo(pagina, 'Contas');
                await expect(
                    pagina.getByRole('link', { name: contas.a.nome, exact: true }),
                ).toBeVisible();
            },
        },
        {
            nome: 'detalhe',
            abrir: async (pagina) => {
                await abrirDetalhePelaBusca(pagina, contas.b.email, contas.b.nome);
            },
        },
        {
            nome: 'Nova conta',
            abrir: async (pagina) => {
                await pagina.goto('/contas/nova');
                await titulo(pagina, 'Nova conta');
                await expect(
                    pagina.getByLabel('Perfil', { exact: true }).locator('option'),
                ).not.toHaveCount(1);
            },
        },
        {
            nome: 'Minha conta',
            abrir: async (pagina) => {
                await pagina.goto('/minha-conta');
                await titulo(pagina, 'Minha conta');
            },
        },
        {
            nome: 'Trocar minha senha',
            abrir: async (pagina) => {
                await pagina.goto('/minha-conta/senha');
                await titulo(pagina, 'Trocar minha senha');
            },
        },
    ];
}

async function semRolagemHorizontal(pagina: Page, estado: string): Promise<void> {
    const medidas = await pagina.evaluate(() => ({
        rolagem: document.documentElement.scrollWidth,
        visivel: document.documentElement.clientWidth,
    }));
    expect(medidas.rolagem, `sem rolagem horizontal em ${estado}`).toBeLessThanOrEqual(
        medidas.visivel,
    );
}

/**
 * Nomes acessíveis das ações, campos e cabeçalhos principais (níveis 1 e 2) do conteúdo
 * (`<main>`), ordenados. O título de cada cartão (nível 3) só existe na variante estreita: na
 * tabela, o nome é o cabeçalho da linha.
 */
async function nomesDoConteudo(pagina: Page): Promise<string[]> {
    const main = pagina.getByRole('main');
    const nomes: string[] = [];
    const localizadores = [
        ['link', main.getByRole('link')],
        ['button', main.getByRole('button')],
        ['heading', main.getByRole('heading', { level: 1 })],
        ['heading', main.getByRole('heading', { level: 2 })],
        ['combobox', main.getByRole('combobox')],
        ['textbox', main.getByRole('textbox')],
    ] as const;
    for (const [papel, localizador] of localizadores) {
        for (const elemento of await localizador.all()) {
            const nome =
                (await elemento.getAttribute('aria-label')) ??
                (papel === 'combobox' || papel === 'textbox'
                    ? await elemento.evaluate(
                          (campo) =>
                              (campo as HTMLInputElement).labels?.[0]?.textContent.trim() ?? '',
                      )
                    : (await elemento.innerText()).trim());
            nomes.push(`${papel}:${nome}`);
        }
    }
    return nomes.sort();
}

test('320 px e 1280 px: sem rolagem horizontal, mesmas ações e cabeçalhos, cada um uma vez', async ({
    page,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.administrador);

    for (const tela of telas()) {
        await page.setViewportSize(LARGA);
        await tela.abrir(page);
        await semRolagemHorizontal(page, `${tela.nome} a 1280 px`);
        const largos = await nomesDoConteudo(page);

        await page.setViewportSize(ESTREITA);
        await tela.abrir(page);
        await semRolagemHorizontal(page, `${tela.nome} a 320 px`);
        const estreitos = await nomesDoConteudo(page);

        expect(estreitos, `mesmos nomes acessíveis em ${tela.nome}`).toEqual(largos);
        await expect(page.getByRole('heading', { level: 1 })).toHaveCount(1);
    }

    // Ações principais encontradas uma única vez (uma variante por vez na árvore).
    await page.goto('/contas');
    await expect(page.getByRole('link', { name: contas.a.nome, exact: true })).toHaveCount(1);
    await expect(page.getByRole('link', { name: 'Nova conta' })).toHaveCount(1);
    await expect(
        page.getByRole('button', { name: `Ações da conta de ${contas.a.nome}`, exact: true }),
    ).toHaveCount(1);
    await expect(page.getByRole('table')).toHaveCount(0);
    await expect(page.getByRole('article').first()).toBeVisible();
});

test('/contas: mudar de 1280 para 320 px e voltar preserva filtro, busca digitada (aplicada sozinha) e página (tabela ↔ cartões)', async ({
    page,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.administrador);
    await page.setViewportSize(LARGA);
    await page.goto('/contas?situacao=ativa&pagina=1');
    await expect(page.getByRole('table', { name: 'Contas' })).toBeVisible();
    await page.getByLabel('Buscar por nome ou e-mail').fill('Pessoa');
    await expect(page).toHaveURL(/\/contas\?busca=Pessoa&situacao=ativa$/);

    await page.setViewportSize(ESTREITA);
    await expect(page.getByRole('table')).toHaveCount(0);
    await expect(page.getByRole('article').first()).toBeVisible();
    await expect(page.getByLabel('Buscar por nome ou e-mail')).toHaveValue('Pessoa');
    await expect(page.getByLabel('Situação')).toHaveValue('ativa');
    await expect(page.getByText(/^Página 1 de \d+$/)).toBeVisible();

    await page.setViewportSize(LARGA);
    await expect(page.getByRole('table', { name: 'Contas' })).toBeVisible();
    await expect(page.getByLabel('Buscar por nome ou e-mail')).toHaveValue('Pessoa');
    await expect(page).toHaveURL(/\/contas\?busca=Pessoa&situacao=ativa$/);
});

/** Abre o diálogo de ações da conta na lista e escolhe "Redefinir senha" (o passo mais alto). */
async function dialogoComCampos(pagina: Page, nome: string): Promise<void> {
    await pagina.goto('/contas');
    await expect(pagina.getByRole('link', { name: nome, exact: true })).toBeVisible();
    const dialogo = await abrirAcoes(pagina, nome);
    await expect(acoesDoDialogo(dialogo).first()).toBeVisible();
    await dialogo.getByRole('button', { name: 'Redefinir senha', exact: true }).click();
    await expect(
        pagina.getByRole('dialog', { name: `Redefinir a senha de ${nome}`, exact: true }),
    ).toBeVisible();
}

/** O diálogo aberto sem rolagem horizontal própria. */
async function dialogoSemRolagemHorizontal(pagina: Page, estado: string): Promise<void> {
    const medidas = await pagina
        .getByRole('dialog')
        .evaluate((dialogo) => ({ rolagem: dialogo.scrollWidth, visivel: dialogo.clientWidth }));
    expect(medidas.rolagem, `diálogo sem rolagem horizontal em ${estado}`).toBeLessThanOrEqual(
        medidas.visivel,
    );
}

test('diálogo de ações a 320 px: tela cheia, sem rolagem horizontal, todas as ações alcançáveis (B6)', async ({
    page,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.administrador);
    await page.setViewportSize(ESTREITA);

    await page.goto('/contas');
    const dialogo = await abrirAcoes(page, contas.a.nome);
    await expect(acoesDoDialogo(dialogo).first()).toBeVisible();
    const caixa = await dialogo.boundingBox();
    expect(caixa, 'diálogo ocupa a tela inteira abaixo de md').toEqual({
        x: 0,
        y: 0,
        width: ESTREITA.width,
        height: ESTREITA.height,
    });
    await semRolagemHorizontal(page, 'diálogo de ações a 320 px');
    await dialogoSemRolagemHorizontal(page, 'passo 1 a 320 px');
    await dialogo.getByRole('button', { name: 'Fechar' }).click();

    await dialogoComCampos(page, contas.a.nome);
    await semRolagemHorizontal(page, 'passo com campos a 320 px');
    await dialogoSemRolagemHorizontal(page, 'passo com campos a 320 px');
    for (const acao of await page.getByRole('dialog').getByRole('button').all()) {
        await acao.scrollIntoViewIfNeeded();
        await expect(acao).toBeInViewport();
    }
    await page.keyboard.press('Escape');
    await expect(page.getByRole('dialog')).toHaveCount(0);
});

test('diálogo de ações a 1280 px: cartão centralizado, não em tela cheia (B6)', async ({
    page,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.administrador);
    await page.goto('/contas');
    const dialogo = await abrirAcoes(page, contas.a.nome);
    await expect(acoesDoDialogo(dialogo).first()).toBeVisible();
    const caixa = await dialogo.boundingBox();
    expect(caixa?.width ?? 0).toBeLessThan(LARGA.width / 2);
    expect(caixa?.x ?? 0).toBeGreaterThan(0);
    await page.keyboard.press('Escape');
});

test.describe('zoom de 200% (640 px com deviceScaleFactor 2)', () => {
    test.use({ viewport: { width: 640, height: 800 }, deviceScaleFactor: 2 });

    test('todas as ações das telas de contas alcançáveis e sem rolagem horizontal', async ({
        page,
    }) => {
        const { contas } = ambiente();
        await entrarAteContexto(page, contas.administrador);
        for (const tela of telas()) {
            await tela.abrir(page);
            await semRolagemHorizontal(page, `${tela.nome} a 640 px`);
            for (const acao of await page.getByRole('main').getByRole('button').all()) {
                await acao.scrollIntoViewIfNeeded();
                await expect(acao).toBeInViewport();
            }
        }
    });

    test('diálogo de ações: tela cheia, sem rolagem horizontal e todas as ações alcançáveis (B6)', async ({
        page,
    }) => {
        const { contas } = ambiente();
        await entrarAteContexto(page, contas.administrador);
        await dialogoComCampos(page, contas.a.nome);
        await semRolagemHorizontal(page, 'passo com campos a 640 px');
        await dialogoSemRolagemHorizontal(page, 'passo com campos a 640 px');
        const caixa = await page.getByRole('dialog').boundingBox();
        expect(caixa?.width).toBe(640);
        for (const acao of await page.getByRole('dialog').getByRole('button').all()) {
            await acao.scrollIntoViewIfNeeded();
            await expect(acao).toBeInViewport();
        }
    });
});

for (const esquema of ['light', 'dark'] as const) {
    test(`axe a 320 px com o esquema ${esquema === 'light' ? 'claro' : 'escuro'}`, async ({
        browser,
    }) => {
        const contexto = await browser.newContext({
            colorScheme: esquema,
            viewport: ESTREITA,
            locale: 'pt-BR',
            timezoneId: 'America/Sao_Paulo',
        });
        const pagina = await contexto.newPage();
        await entrarAteContexto(pagina, ambiente().contas.administrador);
        for (const tela of telas()) {
            await tela.abrir(pagina);
            await verificarAxe(pagina, `${tela.nome} a 320 px (${esquema})`);
        }
        await dialogoComCampos(pagina, ambiente().contas.a.nome);
        await verificarAxe(pagina, `diálogo de ações a 320 px (${esquema})`);
        await contexto.close();
    });
}

test('diálogo de ações por teclado: foco inicial em "Fechar", Tab nas ações, "Voltar" devolve o foco à ação, Esc ao gatilho; avisos com papel (B6)', async ({
    page,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.administrador);
    await abrirDetalhePelaBusca(page, contas.b.email, contas.b.nome);

    const gatilho = page.getByRole('button', {
        name: `Ações da conta de ${contas.b.nome}`,
        exact: true,
    });
    await expect(gatilho).toHaveAttribute('aria-haspopup', 'dialog');
    await gatilho.focus();
    await page.keyboard.press('Enter');
    const dialogo = page.getByRole('dialog', {
        name: `Ações da conta de ${contas.b.nome}`,
        exact: true,
    });
    await expect(dialogo).toBeVisible();
    await expect(dialogo.getByRole('button', { name: 'Fechar' })).toBeFocused();

    // Tab percorre as ações do passo 1; o fundo é inerte (modal nativo): o foco nunca vai a um
    // elemento da página fora do diálogo (depois do último, o navegador o leva à própria barra).
    const acoes = acoesDoDialogo(dialogo);
    const rotulos = await acoes.allTextContents();
    expect(rotulos.length).toBeGreaterThan(1);
    await page.keyboard.press('Tab');
    await expect(acoes.first()).toBeFocused();
    for (let indice = 0; indice < rotulos.length + 2; indice += 1) {
        await page.keyboard.press('Tab');
        expect(
            await page.evaluate(() => {
                const ativo = document.activeElement;
                return (
                    ativo === null || ativo === document.body || ativo.closest('dialog') !== null
                );
            }),
            'o foco não vai à página atrás do diálogo',
        ).toBe(true);
    }

    // Passo da ação pelo teclado; "Voltar" devolve o foco à ação escolhida.
    await dialogo.getByRole('button', { name: 'Encerrar sessões', exact: true }).focus();
    await page.keyboard.press('Enter');
    const passo = page.getByRole('dialog', {
        name: `Encerrar as sessões de ${contas.b.nome}`,
        exact: true,
    });
    await expect(passo.getByRole('button', { name: 'Voltar' })).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(
        dialogo.getByRole('button', { name: 'Encerrar sessões', exact: true }),
    ).toBeFocused();

    // Esc fecha e devolve o foco ao gatilho.
    await page.keyboard.press('Escape');
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect(gatilho).toBeFocused();

    // Aviso de falha: role="alert" (falha simulada do tema, mesma região de avisos da casca).
    await page.route('**/api/v1/me/theme', (rota) =>
        rota.fulfill({
            status: 503,
            contentType: 'application/problem+json',
            body: JSON.stringify({
                type: 'about:blank',
                title: 'Indisponível',
                status: 503,
                code: 'DEPENDENCY_UNAVAILABLE',
                traceId: '0123456789abcdef0123456789abcdef',
            }),
        }),
    );
    const tema = page.getByRole('banner').getByLabel('Tema');
    const anterior = await tema.inputValue();
    await tema.selectOption(anterior === 'dark' ? 'light' : 'dark');
    await expect(
        page.getByRole('alert').filter({ hasText: 'Não foi possível salvar o tema.' }),
    ).toBeVisible();
    await page.unroute('**/api/v1/me/theme');
});

import { randomBytes } from 'node:crypto';
import type { Browser, BrowserContext, Locator, Page } from '@playwright/test';
import {
    aguardarJanelaLogin,
    aguardarJanelaMutacoesContas,
    expect,
    preencherTrocaSenha,
} from './fixtures';

/**
 * Apoio dos specs das telas de contas: dados sintéticos novos a cada execução
 * (`example.invalid`), criação pela interface, ações pelo diálogo e o primeiro acesso de uma conta
 * nova num contexto anônimo separado.
 */

/** Senha sintética dentro da política, diferente a cada chamada. */
export function senhaSintetica(prefixo: string): string {
    return `${prefixo}#${randomBytes(6).toString('hex')}Aa1`;
}

export interface ContaNova {
    nome: string;
    email: string;
    provisoria: string;
    definitiva: string;
}

/** Conta nova, ainda não criada: nome e e-mail únicos na execução. */
export function contaNova(rotulo: string): ContaNova {
    const sufixo = `${Date.now().toString(36)}${randomBytes(2).toString('hex')}`;
    return {
        nome: `Pessoa ${rotulo} ${sufixo}`,
        email: `pessoa.${rotulo.toLowerCase()}.${sufixo}@example.invalid`,
        provisoria: senhaSintetica('Prov'),
        definitiva: senhaSintetica('Def'),
    };
}

/** Hoje no fuso dos testes, como a interface mostra o último acesso. */
export function hoje(): string {
    return new Intl.DateTimeFormat('pt-BR', {
        timeZone: 'America/Sao_Paulo',
        day: '2-digit',
        month: '2-digit',
        year: 'numeric',
    }).format(new Date());
}

/** Região "Dados da conta" do detalhe. */
export function dadosConta(pagina: Page): Locator {
    return pagina.getByRole('region', { name: 'Dados da conta' });
}

/** Valor de um termo (`<dt>`) da região "Dados da conta". */
export function valorDado(pagina: Page, termo: string): Locator {
    return dadosConta(pagina)
        .locator('dt', { hasText: new RegExp(`^${termo}$`) })
        .locator('xpath=following-sibling::dd[1]');
}

/**
 * Preenche "Nova conta" (já aberta) e envia, respeitando a janela local de mutações; espera o
 * detalhe da conta criada e devolve o id.
 */
export async function criarConta(
    pagina: Page,
    conta: ContaNova,
    perfil = 'Usuário',
): Promise<string> {
    await expect(pagina.getByRole('heading', { name: 'Nova conta', level: 1 })).toBeVisible();
    await pagina.getByLabel('Nome de exibição').fill(conta.nome);
    await pagina.getByLabel('E-mail de login').fill(conta.email);
    await pagina.getByLabel('Perfil', { exact: true }).selectOption({ label: perfil });
    await pagina.getByLabel('Senha inicial').fill(conta.provisoria);
    await pagina.getByLabel('Confirme a senha').fill(conta.provisoria);
    await aguardarJanelaMutacoesContas();
    await pagina.getByRole('button', { name: 'Criar conta' }).click();
    await expect(pagina.getByRole('heading', { name: conta.nome, level: 1 })).toBeVisible();
    const id = /\/contas\/([0-9a-f-]{36})$/.exec(pagina.url())?.[1];
    expect(id, 'endereço do detalhe com o id da conta nova').toBeDefined();
    return id ?? '';
}

/** Abre o diálogo de ações pelo botão "Ações da conta de <nome>" e o devolve. */
export async function abrirAcoes(pagina: Page, nome: string): Promise<Locator> {
    await pagina.getByRole('button', { name: `Ações da conta de ${nome}`, exact: true }).click();
    const dialogo = pagina.getByRole('dialog', { name: `Ações da conta de ${nome}`, exact: true });
    await expect(dialogo).toBeVisible();
    return dialogo;
}

/** Ações oferecidas no passo 1 do diálogo aberto. */
export function acoesDoDialogo(dialogo: Locator): Locator {
    return dialogo.getByRole('list', { name: 'Ações disponíveis' }).getByRole('button');
}

/** Abre o diálogo de ações e escolhe uma ação (passo 1). */
export async function escolherAcao(pagina: Page, nome: string, rotulo: string): Promise<void> {
    const dialogo = await abrirAcoes(pagina, nome);
    await dialogo
        .getByRole('list', { name: 'Ações disponíveis' })
        .getByRole('button', { name: rotulo, exact: true })
        .click();
}

/** Linha (tabela) ou cartão da conta na região "Contas encontradas". */
export function itemDaLista(pagina: Page, nome: string): Locator {
    const resultados = pagina.getByRole('region', { name: 'Contas encontradas' });
    return resultados
        .getByRole('row')
        .or(resultados.getByRole('article'))
        .filter({ has: pagina.getByRole('link', { name: nome, exact: true }) });
}

/** Envia o passo aberto do diálogo pelo botão da ação, respeitando a janela de mutações. */
export async function confirmar(pagina: Page, rotulo: string): Promise<void> {
    const dialogo = pagina.getByRole('dialog');
    await expect(dialogo).toBeVisible();
    await aguardarJanelaMutacoesContas();
    await dialogo.getByRole('button', { name: rotulo, exact: true }).click();
}

/** Aviso de sucesso (`role="status"`) com o texto. */
export async function esperarAviso(pagina: Page, texto: string): Promise<void> {
    await expect(pagina.getByRole('status').filter({ hasText: texto })).toBeVisible();
}

/** Busca a conta pelo e-mail em "Contas" e abre o detalhe pelo nome. */
export async function abrirDetalhePelaBusca(
    pagina: Page,
    email: string,
    nome: string,
): Promise<void> {
    await pagina.goto(`/contas?busca=${encodeURIComponent(email)}`);
    // Só na região dos resultados: o cabeçalho tem o nome do usuário como link para "Minha conta".
    await pagina
        .getByRole('region', { name: 'Contas encontradas' })
        .getByRole('link', { name: nome, exact: true })
        .click();
    await expect(pagina.getByRole('heading', { name: nome, level: 1 })).toBeVisible();
}

/**
 * Primeiro acesso da conta nova num contexto anônimo separado: entra com a provisória,
 * cai em `/trocar-senha`, grava a definitiva e chega a "Meu acesso". Devolve o contexto aberto.
 */
export async function primeiroAcessoAnonimo(
    navegador: Browser,
    conta: ContaNova,
): Promise<{ contexto: BrowserContext; pagina: Page; milissegundos: number }> {
    const contexto = await navegador.newContext({
        locale: 'pt-BR',
        timezoneId: 'America/Sao_Paulo',
    });
    const pagina = await contexto.newPage();
    const inicio = Date.now();
    await pagina.goto('/entrar');
    await pagina.getByLabel('Email').fill(conta.email);
    await pagina.getByLabel('Senha').fill(conta.provisoria);
    await aguardarJanelaLogin();
    await pagina.getByRole('button', { name: 'Entrar', exact: true }).click();
    await expect(pagina).toHaveURL(/\/trocar-senha$/);
    await preencherTrocaSenha(pagina, conta.provisoria, conta.definitiva);
    await expect(pagina).toHaveURL(/\/contexto$/);
    await expect(pagina.getByRole('heading', { name: 'Meu acesso', level: 1 })).toBeVisible();
    return { contexto, pagina, milissegundos: Date.now() - inicio };
}

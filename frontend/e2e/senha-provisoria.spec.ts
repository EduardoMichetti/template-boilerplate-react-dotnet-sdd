import type { Page } from '@playwright/test';
import {
    ambiente,
    entrar,
    entrarAteContexto,
    esquecerPrimeiroAcesso,
    expect,
    ganharFoco,
    novaSenhaProvisoria,
    preencherTrocaSenha,
    primeiroAcessoFeito,
    registrarPrimeiroAcesso,
    test,
    verificarAxe,
} from './support/fixtures';

/**
 * Senha provisória e troca da própria senha. Usa a
 * conta C: o primeiro teste dá a ela uma provisória nova pelo host operacional e a troca pela
 * definitiva de `ambiente`; o segundo reaproveita essa definitiva quando o primeiro já rodou. A troca
 * de senha tem limite de 3 por minuto por conta (OpcoesLimiteContas), e os dois testes juntos fazem 3.
 */

function chamadaSenha(pagina: Page) {
    return pagina.waitForResponse(
        (resposta) =>
            resposta.request().method() === 'PUT' &&
            new URL(resposta.url()).pathname === '/api/v1/me/password',
    );
}

/** Entra com a provisória nova e chega a `/trocar-senha`. */
async function entrarComProvisoria(pagina: Page): Promise<string> {
    const { contas } = ambiente();
    const provisoria = novaSenhaProvisoria(contas.c);
    await pagina.goto('/entrar');
    await entrar(pagina, { ...contas.c, senha: provisoria });
    await expect(pagina).toHaveURL(/\/trocar-senha$/);
    await expect(pagina.getByRole('heading', { name: 'Troque sua senha', level: 1 })).toBeVisible();
    return provisoria;
}

test('provisória: só /trocar-senha e "Sair"; /context nega; troca leva a "Meu acesso" sem nova entrada', async ({
    page,
    rede,
}) => {
    const { contas, idTenant, nomeEmpresa } = ambiente();
    const inicio = Date.now();
    const provisoria = await entrarComProvisoria(page);

    // Sem casca e sem dados além da empresa e da conta.
    await expect(page.getByRole('banner')).toHaveCount(0);
    await expect(page.getByRole('navigation')).toHaveCount(0);
    await expect(page.getByText(nomeEmpresa, { exact: true })).toBeVisible();
    await expect(page.getByText(contas.c.nome, { exact: true })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Sair' })).toBeVisible();
    await verificarAxe(page, 'troca obrigatória (claro)');
    await page.emulateMedia({ colorScheme: 'dark' });
    await verificarAxe(page, 'troca obrigatória (escuro)');
    await page.emulateMedia({ colorScheme: 'light' });

    // O servidor é a barreira: /context com a sessão da página responde 403.
    const contexto = await page.request.get('/api/v1/context', {
        headers: { 'X-Tenant-Id': idTenant },
    });
    expect(contexto.status()).toBe(403);
    expect(((await contexto.json()) as { code: string }).code).toBe('PASSWORD_CHANGE_REQUIRED');

    // Deep link para dentro da casca volta à troca.
    await page.goto('/contexto');
    await expect(page).toHaveURL(/\/trocar-senha$/);

    const marca = rede.marcar();
    const troca = chamadaSenha(page);
    await preencherTrocaSenha(page, provisoria, contas.c.senha);
    expect((await troca).status()).toBe(204);
    registrarPrimeiroAcesso(contas.c);

    await expect(page).toHaveURL(/\/contexto$/);
    await expect(page.getByRole('heading', { name: 'Meu acesso', level: 1 })).toBeVisible();
    const decorrido = Date.now() - inicio;
    test.info().annotations.push({
        type: 'troca-provisoria',
        description: `${String(decorrido)} ms`,
    });
    expect(decorrido, 'da entrada à chegada em "Meu acesso"').toBeLessThanOrEqual(60_000);
    expect(rede.chamadasApi(marca, page)).not.toContain('POST /api/v1/sessions');
    await expect(page.getByRole('dialog')).toHaveCount(0);
});

test('"Trocar minha senha": senha atual errada no campo; sucesso encerra a outra sessão e mantém a aba', async ({
    page,
    browser,
}) => {
    const { contas } = ambiente();
    if (primeiroAcessoFeito(contas.c)) {
        await entrarAteContexto(page, contas.c);
    } else {
        const provisoria = await entrarComProvisoria(page);
        await preencherTrocaSenha(page, provisoria, contas.c.senha);
        await expect(page).toHaveURL(/\/contexto$/);
    }

    // Outra sessão da mesma conta, em outro navegador (esquema escuro).
    const outroContexto = await browser.newContext({ colorScheme: 'dark' });
    const outra = await outroContexto.newPage();
    await entrarAteContexto(outra, contas.c);

    // Minha conta → Trocar minha senha.
    await page.getByRole('banner').getByRole('link', { name: contas.c.nome }).click();
    await expect(page.getByRole('heading', { name: 'Minha conta', level: 1 })).toBeVisible();
    await verificarAxe(page, 'minha conta');
    await page.getByRole('link', { name: 'Trocar minha senha' }).click();
    await expect(page.getByRole('heading', { name: 'Trocar minha senha', level: 1 })).toBeVisible();
    await verificarAxe(page, 'trocar minha senha');

    const nova = `${contas.c.senha}-n2`;
    let resposta = chamadaSenha(page);
    await preencherTrocaSenha(page, 'Errada-2026-abcXYZ', nova);
    expect((await resposta).status()).toBe(422);
    const senhaAtual = page.getByLabel('Senha atual', { exact: true });
    await expect(senhaAtual).toHaveAttribute('aria-invalid', 'true');
    await expect(page.getByText('Senha atual incorreta.')).toBeVisible();
    await expect(senhaAtual).toHaveValue('');
    await expect(page.getByLabel('Nova senha', { exact: true })).toHaveValue('');

    // Daqui em diante a definitiva de `ambiente` pode não valer: a próxima execução volta à provisória.
    esquecerPrimeiroAcesso(contas.c);
    resposta = chamadaSenha(page);
    await preencherTrocaSenha(page, contas.c.senha, nova);
    expect((await resposta).status()).toBe(204);
    await expect(
        page.getByRole('status').filter({
            hasText: 'Senha trocada. As outras sessões foram encerradas.',
        }),
    ).toBeVisible();
    await expect(page).toHaveURL(/\/minha-conta\/senha$/);

    // A aba que trocou continua: navega sem nova entrada.
    await page
        .getByRole('navigation', { name: 'Principal' })
        .getByRole('link', { name: 'Meu acesso' })
        .click();
    await expect(page.getByRole('heading', { name: 'Meu acesso', level: 1 })).toBeVisible();
    await expect(page.getByRole('dialog')).toHaveCount(0);

    // A outra sessão foi encerrada: na próxima revalidação abre a nova entrada.
    await ganharFoco(outra);
    await expect(outra.getByRole('dialog', { name: 'Entre novamente' })).toBeVisible();
    await verificarAxe(outra, 'nova entrada (escuro)');
    await outroContexto.close();
});

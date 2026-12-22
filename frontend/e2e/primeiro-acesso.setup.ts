import {
    aguardarJanelaLogin,
    ambiente,
    expect,
    preencherTrocaSenha,
    primeiroAcessoFeito,
    registrarPrimeiroAcesso,
    test,
} from './support/fixtures';

/**
 * Primeiro acesso das contas usadas pelos specs: toda conta nasce com senha
 * provisória; aqui cada uma entra com ela, cai em `/trocar-senha` e grava a definitiva pelo
 * mesmo caminho da interface. Depois disso `entrarAteContexto` dos specs funciona como
 * antes, com a senha definitiva. Idempotente por preparação da stack.
 */
const CONTAS = ['a', 'b', 'tema', 'sem', 'administrador'] as const;

for (const chave of CONTAS) {
    test(`primeiro acesso da conta "${chave}": provisória trocada pela definitiva`, async ({
        page,
    }) => {
        // Lido dentro do teste: `--list` funciona sem a stack preparada.
        const conta = ambiente().contas[chave];
        test.skip(primeiroAcessoFeito(conta), 'primeiro acesso já feito nesta preparação');

        await page.goto('/entrar');
        await page.getByLabel('Email').fill(conta.email);
        await page.getByLabel('Senha').fill(conta.provisoria);
        await aguardarJanelaLogin();
        await page.getByRole('button', { name: 'Entrar', exact: true }).click();

        await expect(page).toHaveURL(/\/trocar-senha$/);
        await expect(
            page.getByRole('heading', { name: 'Troque sua senha', level: 1 }),
        ).toBeVisible();
        await preencherTrocaSenha(page, conta.provisoria, conta.senha);

        await expect(page).toHaveURL(/\/contexto$/);
        await expect(page.getByRole('banner')).toBeVisible();
        registrarPrimeiroAcesso(conta);
        await page.getByRole('banner').getByRole('button', { name: 'Sair' }).click();
        await expect(page).toHaveURL(/\/entrar$/);
    });
}

import {
    abrirAcoes,
    abrirDetalhePelaBusca,
    acoesDoDialogo,
    confirmar,
    contaNova,
    criarConta,
    escolherAcao,
    esperarAviso,
    hoje,
    itemDaLista,
    primeiroAcessoAnonimo,
    senhaSintetica,
    valorDado,
} from './support/contas';
import { simularConflito, simularIndisponivel, simularLimiteTaxa } from './support/falhasApi';
import {
    aguardarJanelaMutacoesContas,
    ambiente,
    entrar,
    entrarAteContexto,
    expect,
    ganharFoco,
    test,
    verificarAxe,
} from './support/fixtures';

/**
 * Telas de contas contra a stack real. O administrador do
 * cliente (`ADM`) faz todas as gravações; contas novas a cada execução (`example.invalid`). A
 * janela local de mutações respeita o limite real de 10 por minuto da conta (`OpcoesLimiteContas`).
 */

const SITUACAO = 'Situação';

test('criação ponta a ponta: o administrador cria, a pessoa troca a provisória e a conta aparece com senha definitiva', async ({
    page,
    browser,
}) => {
    const { contas } = ambiente();
    const conta = contaNova('Criada');
    await entrarAteContexto(page, contas.administrador);

    const inicio = Date.now();
    await page
        .getByRole('navigation', { name: 'Principal' })
        .getByRole('link', { name: 'Contas' })
        .click();
    await expect(page.getByRole('heading', { name: 'Contas', level: 1 })).toBeVisible();
    await page.getByRole('link', { name: 'Nova conta' }).click();
    await criarConta(page, conta);
    await esperarAviso(page, 'Conta criada.');
    await expect(valorDado(page, 'Senha provisória')).toContainText('Pendente');
    const criacao = Date.now() - inicio;

    const pessoa = await primeiroAcessoAnonimo(browser, conta);
    const total = Date.now() - inicio;
    test.info().annotations.push(
        {
            type: 'criacao-ate-uso',
            description: `criação ${String(criacao)} ms; ponta a ponta ${String(total)} ms`,
        },
        {
            type: 'troca-provisoria',
            description: `entrada à chegada em "Meu acesso" ${String(pessoa.milissegundos)} ms`,
        },
    );
    expect(total, 'Criação até a pessoa usar o sistema em até 3 min').toBeLessThanOrEqual(180_000);
    expect(pessoa.milissegundos, 'Troca da provisória em até 1 min').toBeLessThanOrEqual(60_000);
    await pessoa.contexto.close();

    await page.goto(`/contas?busca=${encodeURIComponent(conta.email)}`);
    const linha = page.getByRole('row').filter({ hasText: conta.email });
    await expect(linha).toContainText('Ativa');
    await expect(linha).not.toContainText('Senha provisória');
    await linha.getByRole('link', { name: conta.nome }).click();
    await expect(valorDado(page, 'Último acesso')).toHaveText(hoje());
    await expect(valorDado(page, 'Senha provisória')).toHaveText('Não');
    await expect(valorDado(page, 'Primeiro acesso')).toHaveText('Concluído');
});

test('ações e sessões pela lista, no diálogo e sem ir ao detalhe: cada ação muda a conta-alvo; encerrar sessões leva a aba dela à nova entrada e o bloqueio recusa a entrada', async ({
    page,
    browser,
}) => {
    const { contas } = ambiente();
    const conta = contaNova('Acoes');
    await entrarAteContexto(page, contas.administrador);
    await page.goto('/contas/nova');
    await criarConta(page, conta);
    const alvo = await primeiroAcessoAnonimo(browser, conta);
    const dialogoAlvo = alvo.pagina.getByRole('dialog', { name: 'Entre novamente' });

    // Todas as ações a partir da lista: o endereço não muda.
    const lista = `/contas?busca=${encodeURIComponent(conta.email)}`;
    await page.goto(lista);
    const item = itemDaLista(page, conta.nome);
    await expect(item).toBeVisible();
    const naLista = async () => {
        await expect(page.getByRole('dialog')).toHaveCount(0);
        expect(new URL(page.url()).pathname).toBe('/contas');
    };

    // Encerrar sessões: a próxima operação da aba da pessoa abre a nova entrada.
    await escolherAcao(page, conta.nome, 'Encerrar sessões');
    await expect(
        page.getByRole('dialog', { name: `Encerrar as sessões de ${conta.nome}`, exact: true }),
    ).toBeVisible();
    await confirmar(page, 'Encerrar sessões');
    await esperarAviso(page, 'Sessões encerradas.');
    await naLista();
    await ganharFoco(alvo.pagina);
    await expect(dialogoAlvo).toBeVisible();

    // Bloquear com motivo: um clique no passo; a nova entrada é recusada.
    await escolherAcao(page, conta.nome, 'Bloquear');
    await page.getByLabel('Motivo do bloqueio').selectOption({ label: 'Afastamento' });
    await confirmar(page, 'Bloquear');
    await esperarAviso(page, 'Conta bloqueada.');
    await naLista();
    await expect(item).toContainText('Bloqueada');
    await entrar(dialogoAlvo, {
        chave: 'NOVA',
        nome: conta.nome,
        email: conta.email,
        senha: conta.definitiva,
        provisoria: conta.provisoria,
    });
    await expect(
        dialogoAlvo.getByText(
            'Email ou senha inválidos. Se o problema continuar, fale com o administrador da sua empresa.',
        ),
    ).toBeVisible();
    await alvo.contexto.close();

    // Desbloquear: escolher envia (sem segundo passo).
    await aguardarJanelaMutacoesContas();
    await escolherAcao(page, conta.nome, 'Desbloquear');
    await esperarAviso(page, 'Conta desbloqueada.');
    await naLista();
    await expect(item).toContainText('Ativa');

    // Trocar perfil: a consequência fica no passo.
    await escolherAcao(page, conta.nome, 'Trocar perfil');
    await expect(page.getByRole('dialog')).toContainText(
        `As sessões de ${conta.nome} serão encerradas.`,
    );
    await page.getByLabel('Novo perfil').selectOption({ label: 'Administrador' });
    await confirmar(page, 'Trocar perfil');
    await esperarAviso(page, 'Perfil trocado.');
    await naLista();
    await expect(item).toContainText('Administrador');

    // Redefinir senha: provisória nova pendente.
    const novaProvisoria = senhaSintetica('Redef');
    await escolherAcao(page, conta.nome, 'Redefinir senha');
    await page.getByLabel('Senha provisória', { exact: true }).fill(novaProvisoria);
    await page.getByLabel('Confirme a senha provisória').fill(novaProvisoria);
    await confirmar(page, 'Redefinir senha');
    await esperarAviso(page, 'Senha redefinida.');
    await naLista();
    await expect(item).toContainText('Senha provisória pendente');

    // Desativar com motivo.
    await escolherAcao(page, conta.nome, 'Desativar');
    await page.getByLabel('Motivo da desativação').selectOption({ label: 'Desligamento' });
    await confirmar(page, 'Desativar');
    await esperarAviso(page, 'Conta desativada.');
    await naLista();
    await expect(item).toContainText('Desativada');

    // Reativar com senha provisória nova.
    const provisoriaReativacao = senhaSintetica('Reat');
    await escolherAcao(page, conta.nome, 'Reativar');
    await page.getByLabel('Senha provisória', { exact: true }).fill(provisoriaReativacao);
    await page.getByLabel('Confirme a senha provisória').fill(provisoriaReativacao);
    await confirmar(page, 'Reativar');
    await esperarAviso(page, 'Conta reativada.');
    await naLista();
    await expect(item).toContainText('Ativa');
    expect(new URL(page.url()).searchParams.get('busca')).toBe(conta.email);

    // O detalhe mostra o resultado das ações feitas na lista.
    await abrirDetalhePelaBusca(page, conta.email, conta.nome);
    await expect(valorDado(page, SITUACAO)).toHaveText('Ativa');
    await expect(valorDado(page, 'Perfil')).toHaveText('Administrador');
    await expect(valorDado(page, 'Desativação')).toHaveText('Não');
});

test('permissões: conta "Usuário" não vê "Contas" e /contas direto mostra "Sem permissão"', async ({
    page,
}) => {
    await entrarAteContexto(page, ambiente().contas.a);
    await expect(
        page.getByRole('navigation', { name: 'Principal' }).getByRole('link', { name: 'Contas' }),
    ).toHaveCount(0);

    await page.goto('/contas');
    await expect(page.getByText('Sem permissão', { exact: true })).toBeVisible();
    await expect(page.getByRole('region', { name: 'Contas encontradas' })).toHaveCount(0);
    await verificarAxe(page, 'contas sem permissão');
});

test('própria conta sem ações; conta de suporte só com bloquear, desbloquear e desativar', async ({
    page,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.administrador);

    await abrirDetalhePelaBusca(page, contas.administrador.email, contas.administrador.nome);
    await expect(page.getByRole('button', { name: /^Ações da conta de/ })).toHaveCount(0);
    await expect(page.getByText('Para alterar a sua conta, use Minha conta.')).toBeVisible();

    await abrirDetalhePelaBusca(page, contas.suporte.email, contas.suporte.nome);
    await expect(page.getByText('Suporte', { exact: true })).toBeVisible();
    const dialogo = await abrirAcoes(page, contas.suporte.nome);
    const itens = await acoesDoDialogo(dialogo).allTextContents();
    expect(itens.length).toBeGreaterThan(0);
    expect(itens.every((item) => ['Bloquear', 'Desbloquear', 'Desativar'].includes(item))).toBe(
        true,
    );
    await page.keyboard.press('Escape');
    await expect(dialogo).toHaveCount(0);
});

test('filtros no endereço: voltar e recarregar mantêm a visão; página inválida vira 1', async ({
    page,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.administrador);
    await page.goto('/contas');
    await expect(page.getByRole('heading', { name: 'Contas', level: 1 })).toBeVisible();

    await page.getByLabel('Situação').selectOption({ label: 'Ativa' });
    await expect(page).toHaveURL(/\/contas\?situacao=ativa$/);
    await page.getByLabel('Perfil', { exact: true }).selectOption({ label: 'Usuário' });
    await expect(page).toHaveURL(/\/contas\?situacao=ativa&perfil=usuario$/);
    await page.getByLabel('Ordem').selectOption({ label: 'Último acesso' });
    await page.getByLabel('Buscar por nome ou e-mail').fill(contas.a.nome);
    await page.getByLabel('Buscar por nome ou e-mail').press('Enter');
    await expect(page).toHaveURL(
        /\/contas\?busca=Pessoa\+A&situacao=ativa&perfil=usuario&ordem=acesso$/,
    );
    await expect(page.getByRole('link', { name: contas.a.nome, exact: true })).toBeVisible();

    await page.getByLabel('Último acesso').selectOption({ label: 'Nunca entrou' });
    await expect(page.getByText('Nenhuma conta encontrada')).toBeVisible();

    await page.goBack();
    await expect(page.getByLabel('Último acesso')).toHaveValue('');
    await expect(page.getByRole('link', { name: contas.a.nome, exact: true })).toBeVisible();

    await page.reload();
    await expect(page.getByLabel('Buscar por nome ou e-mail')).toHaveValue(contas.a.nome);
    await expect(page.getByLabel('Situação')).toHaveValue('ativa');
    await expect(page.getByLabel('Perfil', { exact: true })).toHaveValue('usuario');
    await expect(page.getByLabel('Ordem')).toHaveValue('acesso');
    await expect(page.getByRole('link', { name: contas.a.nome, exact: true })).toBeVisible();

    // Busca ao digitar: sem Enter, depois da pausa; apagar refaz a busca vazia na hora.
    await page.goto('/contas');
    const busca = page.getByLabel('Buscar por nome ou e-mail');
    await busca.pressSequentially(contas.b.email);
    await expect.poll(() => new URL(page.url()).searchParams.get('busca')).toBe(contas.b.email);
    await expect(page.getByRole('link', { name: contas.b.nome, exact: true })).toBeVisible();
    await busca.fill('');
    await expect(page).toHaveURL(/\/contas$/);

    await page.goto('/contas?pagina=abc');
    await expect(page.getByText(/^Página 1 de \d+$/)).toBeVisible();
});

test('falhas simuladas: lista 503 com "Tentar de novo"; ação com 409 volta ao passo 1 do diálogo com o detalhe relido; ação com 429 mostra o prazo no diálogo', async ({
    page,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.administrador);

    const indisponivel = await simularIndisponivel(page, 'GET /api/v1/accounts');
    await page.goto('/contas');
    const alerta = page.getByRole('alert').filter({ hasText: 'Serviço indisponível no momento.' });
    await expect(alerta).toBeVisible();
    await expect(alerta.getByText(/^[0-9a-f]{32}$/)).toBeVisible();
    await indisponivel.limpar();
    await alerta.getByRole('button', { name: 'Tentar de novo' }).click();
    await expect(page.getByRole('region', { name: 'Contas encontradas' })).toBeVisible();

    await abrirDetalhePelaBusca(page, contas.b.email, contas.b.nome);
    const encerrar = /^POST \/api\/v1\/accounts\/[^/]+\/end-sessions$/;

    const conflito = await simularConflito(page, encerrar, 'CONTA_ALTERACAO_CONCORRENTE');
    await escolherAcao(page, contas.b.nome, 'Encerrar sessões');
    const releitura = page.waitForResponse(
        (resposta) =>
            resposta.request().method() === 'GET' &&
            /\/api\/v1\/accounts\/[0-9a-f-]{36}$/.test(new URL(resposta.url()).pathname),
    );
    await page.getByRole('dialog').getByRole('button', { name: 'Encerrar sessões' }).click();
    const dialogo = page.getByRole('dialog', {
        name: `Ações da conta de ${contas.b.nome}`,
        exact: true,
    });
    await expect(
        dialogo
            .getByRole('alert')
            .filter({ hasText: 'A conta mudou desde que a tela foi carregada.' }),
    ).toBeVisible();
    await expect(acoesDoDialogo(dialogo).first()).toBeVisible();
    expect((await releitura).status()).toBe(200);
    expect(conflito.respondidas).toBe(1);
    await conflito.limpar();
    await dialogo.getByRole('button', { name: 'Fechar' }).click();

    const limite = await simularLimiteTaxa(page, encerrar, 90);
    await escolherAcao(page, contas.b.nome, 'Encerrar sessões');
    const passo = page.getByRole('dialog');
    await passo.getByRole('button', { name: 'Encerrar sessões' }).click();
    await expect(
        passo.getByRole('alert').filter({
            hasText: 'Muitas ações em pouco tempo. Tente novamente em cerca de 2 minuto(s).',
        }),
    ).toBeVisible();
    await expect(passo.getByRole('button', { name: 'Encerrar sessões' })).toBeDisabled();
    expect(limite.respondidas).toBe(1);
    await limite.limpar();
});

for (const esquema of ['light', 'dark'] as const) {
    test(`axe nas telas de contas com o esquema ${esquema === 'light' ? 'claro' : 'escuro'}: lista, criação, detalhe e diálogo de ações (passo 1 e passo da ação)`, async ({
        browser,
    }) => {
        const { contas } = ambiente();
        const contexto = await browser.newContext({
            colorScheme: esquema,
            locale: 'pt-BR',
            timezoneId: 'America/Sao_Paulo',
        });
        const pagina = await contexto.newPage();
        await entrarAteContexto(pagina, contas.administrador);
        const sufixo = esquema === 'light' ? 'claro' : 'escuro';

        await pagina.goto('/contas');
        await expect(pagina.getByRole('region', { name: 'Contas encontradas' })).toBeVisible();
        await verificarAxe(pagina, `lista de contas (${sufixo})`);

        await pagina.goto('/contas/nova');
        await expect(pagina.getByRole('heading', { name: 'Nova conta', level: 1 })).toBeVisible();
        await pagina.getByRole('button', { name: 'Criar conta' }).click();
        await expect(
            pagina.getByText('O nome de exibição deve ter de 1 a 120 caracteres.'),
        ).toBeVisible();
        await verificarAxe(pagina, `nova conta com erros (${sufixo})`);

        await abrirDetalhePelaBusca(pagina, contas.b.email, contas.b.nome);
        await verificarAxe(pagina, `detalhe (${sufixo})`);
        await escolherAcao(pagina, contas.b.nome, 'Encerrar sessões');
        const passo = pagina.getByRole('dialog', {
            name: `Encerrar as sessões de ${contas.b.nome}`,
            exact: true,
        });
        await expect(passo).toBeVisible();
        await verificarAxe(pagina, `passo da ação (${sufixo})`);
        await passo.getByRole('button', { name: 'Voltar' }).click();
        await expect(acoesDoDialogo(pagina.getByRole('dialog')).first()).toBeVisible();
        await verificarAxe(pagina, `diálogo de ações (${sufixo})`);
        await pagina.getByRole('dialog').getByRole('button', { name: 'Fechar' }).click();
        await expect(pagina.getByRole('dialog')).toHaveCount(0);
        await contexto.close();
    });
}

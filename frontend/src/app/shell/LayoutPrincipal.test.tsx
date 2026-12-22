import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { adiada, FetchSimulado, json, problema, semConteudo } from '../../api/simulacaoFetch';
import { definirLarguraJanela, vigiarArmazenamento } from '../../preparacaoTestes';
import {
    CanalFalso,
    contextoDe,
    caminhoAtual,
    esperarContexto,
    montarAplicacao,
    ROTAS,
    simularSessaoA,
    TENANT,
    TOKEN,
    USUARIO_A,
} from '../aplicacaoTeste';

function navegacao(): HTMLElement {
    return screen.getByRole('navigation', { name: 'Principal' });
}

describe('LayoutPrincipal — casca autenticada', () => {
    let armazenamento: string[];

    beforeEach(() => {
        armazenamento = vigiarArmazenamento();
    });

    afterEach(() => {
        expect(armazenamento).toEqual([]);
    });

    it('landmarks únicos, cabeçalho com empresa e usuário e "Meu acesso" com aria-current', async () => {
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        expect(screen.getAllByRole('banner')).toHaveLength(1);
        expect(screen.getAllByRole('navigation')).toHaveLength(1);
        expect(screen.getAllByRole('main')).toHaveLength(1);
        const cabecalho = screen.getByRole('banner');
        expect(within(cabecalho).getByText(TENANT.displayName)).toBeTruthy();
        expect(within(cabecalho).getByText(USUARIO_A.displayName)).toBeTruthy();
        expect(within(cabecalho).getByRole('button', { name: 'Sair' })).toBeTruthy();
        expect(
            within(navegacao())
                .getByRole('link', { name: 'Meu acesso' })
                .getAttribute('aria-current'),
        ).toBe('page');
    });

    it('"Pular para o conteúdo" é o primeiro focável e leva o foco ao <main>', async () => {
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        await userEvent.tab();
        expect(document.activeElement?.textContent).toBe('Pular para o conteúdo');
        await userEvent.keyboard('{Enter}');

        expect(document.activeElement).toBe(screen.getByRole('main'));
    });

    it('Sair no cabeçalho: 204 → /entrar', async () => {
        montarAplicacao(
            simularSessaoA()
                .responder(ROTAS.token, json(200, TOKEN))
                .responder(ROTAS.logout, semConteudo()),
        );
        await esperarContexto();

        await userEvent.click(
            within(screen.getByRole('banner')).getByRole('button', { name: 'Sair' }),
        );

        expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeTruthy();
        expect(caminhoAtual()).toBe('/entrar');
    });

    it('Sair no cabeçalho: 401 → /entrar com "Sua sessão foi encerrada."', async () => {
        montarAplicacao(
            simularSessaoA()
                .responder(ROTAS.token, json(200, TOKEN))
                .responder(ROTAS.logout, problema(401, 'AUTH_REQUIRED')),
        );
        await esperarContexto();

        await userEvent.click(
            within(screen.getByRole('banner')).getByRole('button', { name: 'Sair' }),
        );

        expect(await screen.findByText('Sua sessão foi encerrada.')).toBeTruthy();
        expect(screen.queryByRole('dialog')).toBeNull();
    });

    it('Sair com falha: aviso role="alert" com referência e "Tentar sair novamente" no topo do <main>, tela preservada', async () => {
        montarAplicacao(
            simularSessaoA()
                .responder(ROTAS.token, json(200, TOKEN), json(200, TOKEN))
                .responder(ROTAS.logout, problema(503, 'DEPENDENCY_UNAVAILABLE'), semConteudo()),
        );
        await esperarContexto();

        await userEvent.click(
            within(screen.getByRole('banner')).getByRole('button', { name: 'Sair' }),
        );

        const aviso = await within(screen.getByRole('main')).findByRole('alert');
        expect(screen.getByRole('main').firstElementChild).toBe(aviso);
        expect(within(aviso).getByRole('button', { name: 'Copiar referência' })).toBeTruthy();
        expect(screen.getByRole('heading', { name: 'Meu acesso' })).toBeTruthy();
        expect(CanalFalso.enviadas).toEqual([]);

        await userEvent.click(within(aviso).getByRole('button', { name: 'Tentar sair novamente' }));
        expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeTruthy();
    });

    it('≥ lg: navegação expandida com rótulo, sem "Expandir menu" nem "Menu"', async () => {
        definirLarguraJanela(1280);
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        const link = within(navegacao()).getByRole('link', { name: 'Meu acesso' });
        expect(link.querySelector('.sr-only')).toBeNull();
        expect(screen.queryByRole('button', { name: /menu/i })).toBeNull();
    });

    it('md–lg: trilho com ícones, nome acessível igual ao rótulo e "Expandir menu"/"Recolher menu"', async () => {
        definirLarguraJanela(900);
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        const link = within(navegacao()).getByRole('link', { name: 'Meu acesso' });
        expect(link.querySelector('.sr-only')?.textContent).toBe('Meu acesso');
        const expandir = within(navegacao()).getByRole('button', { name: 'Expandir menu' });
        expect(expandir.getAttribute('aria-expanded')).toBe('false');
        expect(expandir.getAttribute('aria-controls')).toBe(navegacao().id);
        expect(
            within(screen.getByRole('banner')).queryByRole('button', { name: 'Menu' }),
        ).toBeNull();

        await userEvent.click(expandir);

        const recolher = within(navegacao()).getByRole('button', { name: 'Recolher menu' });
        expect(recolher.getAttribute('aria-expanded')).toBe('true');
        expect(link.querySelector('.sr-only')).toBeNull();
    });

    it('< md: botão "Menu" no cabeçalho abre o painel com o usuário no topo; item e Esc fecham, foco volta ao botão', async () => {
        definirLarguraJanela(375);
        montarAplicacao(simularSessaoA());
        await esperarContexto();
        const cabecalho = screen.getByRole('banner');
        const menu = within(cabecalho).getByRole('button', { name: 'Menu' });
        expect(menu.getAttribute('aria-expanded')).toBe('false');
        expect(screen.queryByRole('navigation')).toBeNull();
        expect(within(cabecalho).queryByText(USUARIO_A.displayName)).toBeNull();
        expect(menu.className).toContain('min-h-11');
        expect(menu.className).toContain('min-w-11');

        await userEvent.click(menu);

        expect(menu.getAttribute('aria-expanded')).toBe('true');
        expect(menu.getAttribute('aria-controls')).toBe(navegacao().id);
        expect(navegacao().firstElementChild?.textContent).toBe(USUARIO_A.displayName);
        expect(within(navegacao()).getByRole('link', { name: 'Meu acesso' }).className).toContain(
            'min-h-11',
        );

        await userEvent.click(within(navegacao()).getByRole('link', { name: 'Meu acesso' }));
        expect(menu.getAttribute('aria-expanded')).toBe('false');

        await userEvent.click(menu);
        await userEvent.keyboard('{Escape}');
        expect(menu.getAttribute('aria-expanded')).toBe('false');
        expect(document.activeElement).toBe(menu);
    });

    it('a faixa acompanha a largura da janela', async () => {
        definirLarguraJanela(1280);
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        act(() => {
            definirLarguraJanela(375);
        });

        expect(
            within(screen.getByRole('banner')).getByRole('button', { name: 'Menu' }),
        ).toBeTruthy();
    });

    it('empresa indisponível: cabeçalho (empresa e Sair) sem navegação', async () => {
        montarAplicacao(
            new FetchSimulado()
                .sempre(ROTAS.tenant, () => json(200, TENANT))
                .responder(ROTAS.me, problema(409, 'TENANT_UNAVAILABLE')),
        );

        expect(await screen.findByText('Empresa indisponível no momento.')).toBeTruthy();
        expect(within(screen.getByRole('banner')).getByText(TENANT.displayName)).toBeTruthy();
        expect(
            within(screen.getByRole('banner')).getByRole('button', { name: 'Sair' }),
        ).toBeTruthy();
        expect(screen.queryByRole('navigation')).toBeNull();
    });

    it('página não encontrada: dentro da casca com sessão; fora dela sem sessão, com link para /entrar', async () => {
        const { unmount } = montarAplicacao(simularSessaoA(), '/inexistente');
        expect(await screen.findByRole('heading', { name: 'Página não encontrada' })).toBeTruthy();
        expect(screen.getByRole('banner')).toBeTruthy();
        expect(screen.getByRole('link', { name: 'Ir para Meu acesso' }).getAttribute('href')).toBe(
            '/contexto',
        );
        unmount();

        montarAplicacao(
            new FetchSimulado()
                .sempre(ROTAS.tenant, () => json(200, TENANT))
                .responder(ROTAS.me, problema(401, 'AUTH_REQUIRED')),
            '/inexistente',
        );
        expect(await screen.findByRole('heading', { name: 'Página não encontrada' })).toBeTruthy();
        expect(screen.queryByRole('banner')).toBeNull();
        expect(screen.getByRole('link', { name: 'Ir para a entrada' }).getAttribute('href')).toBe(
            '/entrar',
        );
    });

    it('carregando, indisponível, entrada e saída por outra aba ficam fora da casca', async () => {
        montarAplicacao(
            new FetchSimulado().responder(ROTAS.tenant, problema(503, 'DEPENDENCY_UNAVAILABLE')),
        );
        expect(await screen.findByRole('heading', { name: 'Serviço indisponível' })).toBeTruthy();
        expect(screen.queryByRole('banner')).toBeNull();
    });

    it('carregando fica fora da casca', () => {
        montarAplicacao(
            new FetchSimulado().responder(
                ROTAS.tenant,
                () => new Promise<Response>(() => undefined),
            ),
        );
        expect(screen.getByRole('status').textContent).toContain('Carregando');
        expect(screen.queryByRole('banner')).toBeNull();
    });

    it('saída por outra aba fica fora da casca', async () => {
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        act(() => {
            CanalFalso.receber({ tipo: 'logout' });
        });

        expect(await screen.findByText('Você saiu em outra aba.')).toBeTruthy();
        expect(screen.queryByRole('banner')).toBeNull();
        expect(screen.queryByRole('navigation')).toBeNull();
    });

    it('troca de rota sem recarregar a página e foco no título da tela; nenhum item anuncia módulos', async () => {
        const simulado = simularSessaoA().sempre(ROTAS.me, () => json(200, USUARIO_A));
        montarAplicacao(simulado, '/inexistente');
        await screen.findByRole('heading', { name: 'Página não encontrada' });
        const casca = screen.getByRole('banner');

        await userEvent.click(within(navegacao()).getByRole('link', { name: 'Meu acesso' }));

        await esperarContexto();
        expect(screen.getByRole('banner')).toBe(casca);
        await waitFor(() => {
            expect(document.activeElement).toBe(
                screen.getByRole('heading', { name: 'Meu acesso' }),
            );
        });
        expect(within(navegacao()).getAllByRole('link')).toHaveLength(1);
        expect(document.body.textContent).not.toMatch(/m[óo]dulo/i);
    });
});

describe('LayoutPrincipal — tema e minha conta', () => {
    let armazenamento: string[];

    beforeEach(() => {
        armazenamento = vigiarArmazenamento();
    });

    afterEach(() => {
        expect(armazenamento).toEqual([]);
        document.documentElement.removeAttribute('data-tema');
    });

    function seletorTema(dentro: HTMLElement): HTMLSelectElement {
        return within(dentro).getByRole<HTMLSelectElement>('combobox', { name: 'Tema' });
    }

    it('≥ md: seletor "Tema" nativo na barra do usuário, com rótulo visível, opções e valor atual', async () => {
        // Arrange
        definirLarguraJanela(1280);
        const simulado = simularSessaoA(new FetchSimulado());

        // Act
        montarAplicacao(simulado);
        await esperarContexto();

        // Assert
        const seletor = seletorTema(screen.getByRole('banner'));
        expect(seletor.tagName).toBe('SELECT');
        expect([...seletor.options].map((opcao) => opcao.text)).toEqual([
            'Sistema',
            'Claro',
            'Escuro',
        ]);
        expect(seletor.value).toBe('system');
        const rotulo = document.querySelector(`label[for="${seletor.id}"]`);
        expect(rotulo?.textContent).toBe('Tema');
        expect(rotulo?.classList.contains('sr-only')).toBe(false);
    });

    it('nome do usuário é link para "Minha conta"', async () => {
        // Arrange
        definirLarguraJanela(1280);

        // Act
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        // Assert
        const link = within(screen.getByRole('banner')).getByRole('link', {
            name: USUARIO_A.displayName,
        });
        expect(link.getAttribute('href')).toBe('/minha-conta');
    });

    it('< md: nome (link) e seletor "Tema" no topo do painel "Menu", fora do cabeçalho', async () => {
        // Arrange
        definirLarguraJanela(375);
        montarAplicacao(simularSessaoA());
        await esperarContexto();
        const cabecalho = screen.getByRole('banner');
        expect(within(cabecalho).queryByRole('combobox', { name: 'Tema' })).toBeNull();

        // Act
        await userEvent.click(within(cabecalho).getByRole('button', { name: 'Menu' }));

        // Assert
        expect(navegacao().firstElementChild?.textContent).toBe(USUARIO_A.displayName);
        expect(
            within(navegacao())
                .getByRole('link', { name: USUARIO_A.displayName })
                .getAttribute('href'),
        ).toBe('/minha-conta');
        expect(seletorTema(navegacao()).value).toBe('system');
    });

    it('troca otimista: aplica na hora e grava com PUT /me/theme', async () => {
        // Arrange
        definirLarguraJanela(1280);
        const resposta = adiada();
        const simulado = simularSessaoA()
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.tema, resposta.resposta);
        montarAplicacao(simulado);
        await esperarContexto();

        // Act
        await userEvent.selectOptions(seletorTema(screen.getByRole('banner')), 'Escuro');

        // Assert
        expect(document.documentElement.getAttribute('data-tema')).toBe('escuro');
        expect(seletorTema(screen.getByRole('banner')).value).toBe('dark');
        await waitFor(() => {
            expect(simulado.chamadasDe(ROTAS.tema)).toHaveLength(1);
        });
        expect(simulado.chamadasDe(ROTAS.tema)[0]?.corpo).toBe(JSON.stringify({ theme: 'dark' }));
        resposta.liberar(semConteudo());
        await waitFor(() => {
            expect(screen.queryByRole('alert')).toBeNull();
        });
        expect(document.documentElement.getAttribute('data-tema')).toBe('escuro');
    });

    it('falha ao salvar → volta ao anterior e avisa em role="alert"', async () => {
        // Arrange
        definirLarguraJanela(1280);
        const simulado = simularSessaoA()
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.tema, problema(503, 'DEPENDENCY_UNAVAILABLE'));
        montarAplicacao(simulado);
        await esperarContexto();

        // Act
        await userEvent.selectOptions(seletorTema(screen.getByRole('banner')), 'Claro');

        // Assert
        const aviso = await screen.findByRole('alert');
        expect(aviso.textContent).toBe('Não foi possível salvar o tema. Tente de novo.');
        expect(seletorTema(screen.getByRole('banner')).value).toBe('system');
        expect(document.documentElement.hasAttribute('data-tema')).toBe(false);
    });

    it('telas sem sessão (entrada) não têm seletor de tema', async () => {
        // Arrange
        const simulado = new FetchSimulado()
            .sempre(ROTAS.tenant, () => json(200, TENANT))
            .responder(ROTAS.me, problema(401, 'AUTH_REQUIRED'));

        // Act
        montarAplicacao(simulado, '/entrar');
        await screen.findByRole('heading', { name: 'Entrar' });

        // Assert
        expect(screen.queryByRole('combobox', { name: 'Tema' })).toBeNull();
    });
});

describe('LayoutPrincipal — item "Contas"', () => {
    function rotulosNavegacao(): string[] {
        return within(navegacao())
            .getAllByRole('link')
            .filter((link) => link.getAttribute('href') !== '/minha-conta')
            .map((link) => link.textContent);
    }

    async function abrirComPermissoes(permissoes: string[]): Promise<void> {
        const contexto = {
            ...contextoDe(USUARIO_A),
            permissions: ['foundation.context.read', ...permissoes],
        };
        montarAplicacao(
            new FetchSimulado()
                .sempre(ROTAS.tenant, () => json(200, TENANT))
                .responder(ROTAS.me, json(200, USUARIO_A))
                .sempre(ROTAS.contexto, () => json(200, contexto)),
        );
        await esperarContexto();
    }

    it.each([1280, 900, 375])(
        'com foundation.accounts.read, "Contas" vem depois de "Meu acesso" (%i px)',
        async (largura) => {
            // Arrange
            definirLarguraJanela(largura);
            await abrirComPermissoes(['foundation.accounts.read']);

            // Act
            if (largura < 768) {
                await userEvent.click(
                    within(screen.getByRole('banner')).getByRole('button', { name: 'Menu' }),
                );
            }

            // Assert
            await waitFor(() => {
                expect(rotulosNavegacao()).toEqual(['Meu acesso', 'Contas']);
            });
            expect(
                within(navegacao()).getByRole('link', { name: 'Contas' }).getAttribute('href'),
            ).toBe('/contas');
        },
    );

    it.each([1280, 900, 375])(
        'sem foundation.accounts.read, só "Meu acesso" (%i px)',
        async (largura) => {
            // Arrange
            definirLarguraJanela(largura);
            await abrirComPermissoes([]);

            // Act
            if (largura < 768) {
                await userEvent.click(
                    within(screen.getByRole('banner')).getByRole('button', { name: 'Menu' }),
                );
            }

            // Assert
            expect(rotulosNavegacao()).toEqual(['Meu acesso']);
        },
    );

    it('/context com 403: sem "Contas"', async () => {
        // Arrange
        definirLarguraJanela(1280);

        // Act
        montarAplicacao(
            new FetchSimulado()
                .sempre(ROTAS.tenant, () => json(200, TENANT))
                .responder(ROTAS.me, json(200, USUARIO_A))
                .sempre(ROTAS.contexto, () => problema(403, 'TENANT_ACCESS_DENIED')),
        );
        await screen.findByText('Sua conta não tem permissão para ver o contexto de acesso.');

        // Assert
        expect(rotulosNavegacao()).toEqual(['Meu acesso']);
    });
});

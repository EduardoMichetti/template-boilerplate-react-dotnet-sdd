import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeAll, beforeEach, describe, expect, it } from 'vitest';
import { adiada, json, problema, TRACE_ID } from '../../api/simulacaoFetch';
import type { AccountDetail, AccountSummary } from '../../api/tipos';
import {
    caminhoAtual,
    montarAplicacao,
    precarregarTelasSobDemanda,
} from '../../app/aplicacaoTeste';
import { definirLarguraJanela, vigiarArmazenamento } from '../../preparacaoTestes';
import {
    abrirAcoes,
    acoesDoDialogo,
    ADMINISTRADOR,
    ANA,
    BRUNO,
    DETALHE_ANA,
    escolherAcao,
    ID_ANA,
    ID_BRUNO,
    LER,
    pagina,
    ROTAS_CONTAS,
    simularSessaoAdministrador,
} from './apoioTestesContas';

async function abrirLista(simulado = simularSessaoAdministrador(), caminho = '/contas') {
    const montado = montarAplicacao(simulado, caminho);
    await screen.findByRole('heading', { name: 'Contas', level: 1 });
    return montado;
}

function regiaoResultados(): HTMLElement {
    return screen.getByRole('region', { name: 'Contas encontradas' });
}

describe('TelaListaContas — filtros e página no endereço', () => {
    let armazenamento: string[];

    beforeAll(async () => {
        await precarregarTelasSobDemanda();
    });

    beforeEach(() => {
        armazenamento = vigiarArmazenamento();
    });

    afterEach(() => {
        expect(armazenamento).toEqual([]);
    });

    it('lê os filtros do endereço, consulta a API com eles e mostra os itens', async () => {
        // Arrange
        const consulta =
            'search=ana&status=active&profile=usuario&lastAccess=over30&sort=lastAccess&page=2';
        const simulado = simularSessaoAdministrador().responder(
            ROTAS_CONTAS.lista(consulta),
            json(200, pagina([ANA], 2, 21)),
        );

        // Act
        await abrirLista(
            simulado,
            '/contas?busca=ana&situacao=ativa&perfil=usuario&acesso=30&ordem=acesso&pagina=2',
        );

        // Assert
        expect(await screen.findByRole('link', { name: ANA.displayName })).toBeTruthy();
        expect(screen.getByLabelText<HTMLInputElement>('Buscar por nome ou e-mail').value).toBe(
            'ana',
        );
        expect(screen.getByLabelText<HTMLSelectElement>('Situação').value).toBe('ativa');
        expect(screen.getByLabelText<HTMLSelectElement>('Último acesso').value).toBe('30');
        expect(screen.getByLabelText<HTMLSelectElement>('Ordem').value).toBe('acesso');
        await waitFor(() => {
            expect(screen.getByLabelText<HTMLSelectElement>('Perfil').value).toBe('usuario');
        });
        expect(screen.getByText('Página 2 de 2')).toBeTruthy();
        expect(screen.getByText('21 contas')).toBeTruthy();
    });

    it('mudar um filtro grava no endereço e volta à página 1', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista('page=2'), json(200, pagina([ANA], 2, 21)))
            .responder(ROTAS_CONTAS.lista('status=blocked'), json(200, pagina([BRUNO])));
        await abrirLista(simulado, '/contas?pagina=2');
        await screen.findByRole('link', { name: ANA.displayName });

        // Act
        await userEvent.selectOptions(screen.getByLabelText('Situação'), 'Bloqueada');

        // Assert
        expect(await screen.findByRole('link', { name: BRUNO.displayName })).toBeTruthy();
        expect(caminhoAtual()).toBe('/contas?situacao=bloqueada');
    });

    it('digitar busca sozinho depois da pausa (400 ms), uma consulta só, sem Enter nem "Buscar"', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA, BRUNO])))
            .responder(ROTAS_CONTAS.lista('search=bru'), json(200, pagina([BRUNO])));
        await abrirLista(simulado);
        await screen.findByRole('link', { name: ANA.displayName });

        // Act
        await userEvent.type(screen.getByLabelText('Buscar por nome ou e-mail'), 'bru');

        // Assert
        expect(simulado.chamadasDe(ROTAS_CONTAS.lista('search=bru'))).toHaveLength(0);
        await waitFor(() => {
            expect(screen.queryByRole('link', { name: ANA.displayName })).toBeNull();
        });
        expect(caminhoAtual()).toBe('/contas?busca=bru');
        expect(
            simulado.rotas().filter((rota) => rota.startsWith(ROTAS_CONTAS.lista('search='))),
        ).toEqual([ROTAS_CONTAS.lista('search=bru')]);
        expect(
            screen.getByRole('status', {
                name: (_nome, elemento) => elemento.textContent === '1 conta',
            }),
        ).toBeTruthy();
    });

    it('Enter e "Buscar" aplicam na hora, aparados, sem esperar a pausa', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA, BRUNO])))
            .responder(ROTAS_CONTAS.lista('search=bru'), json(200, pagina([BRUNO])))
            .responder(ROTAS_CONTAS.lista('search=ana'), json(200, pagina([ANA])));
        await abrirLista(simulado);
        await screen.findByRole('link', { name: ANA.displayName });
        const campo = screen.getByLabelText('Buscar por nome ou e-mail');

        // Act
        await userEvent.type(campo, '  bru {Enter}');
        const depoisEnter = caminhoAtual();
        await userEvent.clear(campo);
        await userEvent.type(campo, 'ana');
        await userEvent.click(screen.getByRole('button', { name: 'Buscar' }));

        // Assert
        expect(depoisEnter).toBe('/contas?busca=bru');
        expect(caminhoAtual()).toBe('/contas?busca=ana');
        expect(await screen.findByRole('link', { name: ANA.displayName })).toBeTruthy();
    });

    it('apagar o texto (ou o × do campo) refaz a busca vazia na hora', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista('search=bru'), json(200, pagina([BRUNO])))
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA, BRUNO])));
        await abrirLista(simulado, '/contas?busca=bru');
        await screen.findByRole('link', { name: BRUNO.displayName });

        // Act
        await userEvent.clear(screen.getByLabelText('Buscar por nome ou e-mail'));

        // Assert
        expect(caminhoAtual()).toBe('/contas');
        expect(await screen.findByRole('link', { name: ANA.displayName })).toBeTruthy();
    });

    it('a busca automática não come o espaço de quem continua digitando', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA, BRUNO])))
            .sempre(ROTAS_CONTAS.lista('search=ana'), () => json(200, pagina([ANA])));
        await abrirLista(simulado);
        await screen.findByRole('link', { name: ANA.displayName });
        const campo = screen.getByLabelText<HTMLInputElement>('Buscar por nome ou e-mail');

        // Act
        await userEvent.type(campo, 'ana ');
        await waitFor(() => {
            expect(caminhoAtual()).toBe('/contas?busca=ana');
        });

        // Assert
        expect(campo.value).toBe('ana ');
    });

    it('página seguinte: a anterior fica visível e esmaecida com aria-busy enquanto a nova carrega', async () => {
        // Arrange
        const proxima = adiada();
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA], 1, 21)))
            .responder(ROTAS_CONTAS.lista('page=2'), proxima.resposta);
        await abrirLista(simulado);
        await screen.findByRole('link', { name: ANA.displayName });

        // Act
        await userEvent.click(screen.getByRole('button', { name: 'Próxima' }));

        // Assert
        await waitFor(() => {
            expect(regiaoResultados().getAttribute('aria-busy')).toBe('true');
        });
        expect(
            within(regiaoResultados()).getByRole('link', { name: ANA.displayName }),
        ).toBeTruthy();
        expect(caminhoAtual()).toBe('/contas?pagina=2');
        await act(async () => {
            proxima.liberar(json(200, pagina([BRUNO], 2, 21)));
            await Promise.resolve();
        });
        expect(await screen.findByRole('link', { name: BRUNO.displayName })).toBeTruthy();
        expect(regiaoResultados().getAttribute('aria-busy')).toBe('false');
    });
});

describe('TelaListaContas — estados', () => {
    let armazenamento: string[];

    beforeAll(async () => {
        await precarregarTelasSobDemanda();
    });

    beforeEach(() => {
        armazenamento = vigiarArmazenamento();
    });

    afterEach(() => {
        expect(armazenamento).toEqual([]);
    });

    it('nenhuma conta na busca → "Nenhuma conta encontrada" e "Limpar filtros" limpa o endereço', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista('search=zz'), json(200, pagina([])))
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA])));
        await abrirLista(simulado, '/contas?busca=zz');
        expect(await screen.findByText('Nenhuma conta encontrada')).toBeTruthy();

        // Act
        await userEvent.click(screen.getByRole('button', { name: 'Limpar filtros' }));

        // Assert
        expect(await screen.findByRole('link', { name: ANA.displayName })).toBeTruthy();
        expect(caminhoAtual()).toBe('/contas');
        expect(screen.getByLabelText<HTMLInputElement>('Buscar por nome ou e-mail').value).toBe('');
    });

    it('página além da última → "Esta página não existe" e "Ir para a primeira página"', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista('page=9'), json(200, pagina([], 9, 2)))
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA, BRUNO])));
        await abrirLista(simulado, '/contas?pagina=9');
        expect(await screen.findByText('Esta página não existe')).toBeTruthy();

        // Act
        await userEvent.click(screen.getByRole('button', { name: 'Ir para a primeira página' }));

        // Assert
        expect(await screen.findByRole('link', { name: ANA.displayName })).toBeTruthy();
        expect(caminhoAtual()).toBe('/contas');
    });

    it('com foundation.accounts.manage: "Nova conta" e o menu de ações em cada item', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador().responder(
            ROTAS_CONTAS.lista(),
            json(200, pagina([ANA, BRUNO])),
        );

        // Act
        await abrirLista(simulado);
        await screen.findByRole('link', { name: ANA.displayName });

        // Assert
        expect(screen.getByRole('link', { name: 'Nova conta' }).getAttribute('href')).toBe(
            '/contas/nova',
        );
        expect(
            screen.getByRole('button', { name: `Ações da conta de ${ANA.displayName}` }),
        ).toBeTruthy();
        expect(
            screen.getByRole('button', { name: `Ações da conta de ${BRUNO.displayName}` }),
        ).toBeTruthy();
    });

    it('só com foundation.accounts.read: lista sem "Nova conta" e sem menu de ações', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador([LER]).responder(
            ROTAS_CONTAS.lista(),
            json(200, pagina([ANA])),
        );

        // Act
        await abrirLista(simulado);
        await screen.findByRole('link', { name: ANA.displayName });

        // Assert
        expect(screen.queryByRole('link', { name: 'Nova conta' })).toBeNull();
        expect(screen.queryByRole('button', { name: /^Ações da conta de/ })).toBeNull();
    });

    it('sem foundation.accounts.read em /context → "Sem permissão" e nenhuma leitura de contas', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador([]);

        // Act
        await abrirLista(simulado);

        // Assert
        expect(await screen.findByText('Sem permissão')).toBeTruthy();
        expect(simulado.rotas().filter((rota) => rota.includes('/api/v1/accounts'))).toEqual([]);
    });

    it('403 da API → "Sem permissão" no lugar da lista', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador().responder(
            ROTAS_CONTAS.lista(),
            problema(403, 'TENANT_ACCESS_DENIED'),
        );

        // Act
        await abrirLista(simulado);

        // Assert
        expect(await screen.findByText('Sem permissão')).toBeTruthy();
        expect(screen.queryByRole('region', { name: 'Contas encontradas' })).toBeNull();
    });

    it('503 → mensagem com referência; "Tentar de novo" é manual e recupera a lista', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista(), problema(503, 'DEPENDENCY_UNAVAILABLE'))
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA])));
        await abrirLista(simulado);
        const alerta = await screen.findByRole('alert');
        expect(alerta.textContent).toContain('Serviço indisponível no momento.');
        expect(within(alerta).getByText(TRACE_ID)).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.lista())).toHaveLength(1);

        // Act
        await userEvent.click(within(alerta).getByRole('button', { name: 'Tentar de novo' }));

        // Assert
        expect(await screen.findByRole('link', { name: ANA.displayName })).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.lista())).toHaveLength(2);
    });
});

describe('TelaListaContas — variantes por largura', () => {
    beforeAll(async () => {
        await precarregarTelasSobDemanda();
    });

    it('≥ lg: tabela com legenda oculta, <th scope="col"> e o nome como <th scope="row">; sem cartões', async () => {
        // Arrange
        definirLarguraJanela(1280);
        const simulado = simularSessaoAdministrador().responder(
            ROTAS_CONTAS.lista(),
            json(200, pagina([ANA, BRUNO])),
        );

        // Act
        await abrirLista(simulado);
        await screen.findByRole('link', { name: ANA.displayName });

        // Assert
        const tabela = screen.getByRole('table', { name: 'Contas' });
        expect(tabela.querySelector('caption')?.className).toContain('sr-only');
        expect(
            within(tabela)
                .getAllByRole('columnheader')
                .every((celula) => celula.getAttribute('scope') === 'col'),
        ).toBe(true);
        const linhas = within(tabela).getAllByRole('rowheader');
        expect(linhas.map((celula) => [celula.textContent, celula.getAttribute('scope')])).toEqual([
            [ANA.displayName, 'row'],
            [BRUNO.displayName, 'row'],
        ]);
        expect(within(tabela).getByText('Bloqueada até 14:35')).toBeTruthy();
        expect(within(tabela).getByText('Senha provisória pendente')).toBeTruthy();
        expect(within(tabela).getByText('Nunca entrou')).toBeTruthy();
        expect(within(tabela).getByText('15/12/2026')).toBeTruthy();
        expect(screen.queryAllByRole('article')).toHaveLength(0);
    });

    it('< lg: cartões (<ul>/<li>/<article> com título) com as mesmas informações; sem tabela', async () => {
        // Arrange
        definirLarguraJanela(800);
        const simulado = simularSessaoAdministrador().responder(
            ROTAS_CONTAS.lista(),
            json(200, pagina([ANA, BRUNO])),
        );

        // Act
        await abrirLista(simulado);
        await screen.findByRole('link', { name: ANA.displayName });

        // Assert
        expect(screen.queryByRole('table')).toBeNull();
        const lista = within(regiaoResultados()).getByRole('list');
        const itens = within(lista).getAllByRole('listitem');
        expect(itens).toHaveLength(2);
        const [, segundo] = itens;
        if (segundo === undefined) {
            throw new Error('O segundo item não tem cartão.');
        }
        const cartao = within(segundo).getByRole('article');
        expect(within(cartao).getByRole('heading', { name: BRUNO.displayName })).toBeTruthy();
        expect(within(cartao).getByText(BRUNO.email)).toBeTruthy();
        expect(within(cartao).getByText('Bloqueada até 14:35')).toBeTruthy();
        expect(within(cartao).getByText('Senha provisória pendente')).toBeTruthy();
        expect(within(cartao).getByText('Nunca entrou')).toBeTruthy();
        expect(within(cartao).getByText('02/12/2026')).toBeTruthy();
    });

    it('mudar a largura preserva o texto digitado, os filtros, a página e o diálogo aberto no passo', async () => {
        // Arrange
        definirLarguraJanela(1280);
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista('status=active&page=2'), json(200, pagina([ANA], 2, 21)))
            .responder(
                ROTAS_CONTAS.lista('search=ana&status=active'),
                json(200, pagina([ANA], 1, 21)),
            )
            .sempre(ROTAS_CONTAS.detalhe(ID_ANA), () => json(200, DETALHE_ANA));
        await abrirLista(simulado, '/contas?situacao=ativa&pagina=2');
        await screen.findByRole('link', { name: ANA.displayName });
        await userEvent.type(screen.getByLabelText('Buscar por nome ou e-mail'), 'ana');
        await waitFor(() => {
            expect(caminhoAtual()).toBe('/contas?busca=ana&situacao=ativa');
        });
        await screen.findByText('Página 1 de 2');
        await escolherAcao(ANA.displayName, 'Bloquear');
        await userEvent.selectOptions(screen.getByLabelText('Motivo do bloqueio'), 'Afastamento');

        // Act
        act(() => {
            definirLarguraJanela(375);
        });

        // Assert
        expect(screen.queryByRole('table')).toBeNull();
        expect(screen.getAllByRole('article')).toHaveLength(1);
        expect(screen.getByLabelText<HTMLInputElement>('Buscar por nome ou e-mail').value).toBe(
            'ana',
        );
        expect(screen.getByLabelText<HTMLSelectElement>('Situação').value).toBe('ativa');
        expect(screen.getByText('Página 1 de 2')).toBeTruthy();
        expect(caminhoAtual()).toBe('/contas?busca=ana&situacao=ativa');
        expect(screen.getByRole('dialog', { name: `Bloquear ${ANA.displayName}` })).toBeTruthy();
        expect(screen.getByLabelText<HTMLSelectElement>('Motivo do bloqueio').value).toBe('leave');
        expect(simulado.chamadasDe(ROTAS_CONTAS.detalhe(ID_ANA))).toHaveLength(1);
        expect(simulado.chamadasDe(ROTAS_CONTAS.lista('search=ana&status=active'))).toHaveLength(1);
    });
});

describe('TelaListaContas — diálogo de ações sem sair da lista', () => {
    let armazenamento: string[];

    beforeAll(async () => {
        await precarregarTelasSobDemanda();
    });

    beforeEach(() => {
        armazenamento = vigiarArmazenamento();
        definirLarguraJanela(1280);
    });

    afterEach(() => {
        expect(armazenamento).toEqual([]);
    });

    const DETALHE_BRUNO: AccountDetail = {
        ...BRUNO,
        administrativeBlock: true,
        blockReason: 'other',
        firstAccessCompleted: false,
        availableActions: ['unblock', 'deactivate'],
    };

    function avisoSucesso(texto: string) {
        return screen.findByRole('status', {
            name: (_nome, elemento) => elemento.textContent.includes(texto),
        });
    }

    it('"Ações" abre o diálogo na hora, com "Carregando ações…", e lista só as availableActions', async () => {
        // Arrange
        const detalhe = adiada();
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA])))
            .responder(ROTAS_CONTAS.detalhe(ID_ANA), detalhe.resposta);
        await abrirLista(simulado);
        await screen.findByRole('link', { name: ANA.displayName });
        expect(simulado.chamadasDe(ROTAS_CONTAS.detalhe(ID_ANA))).toHaveLength(0);
        expect(
            screen
                .getByRole('button', { name: `Ações da conta de ${ANA.displayName}` })
                .getAttribute('aria-haspopup'),
        ).toBe('dialog');

        // Act
        const dialogo = await abrirAcoes(ANA.displayName);

        // Assert
        expect(within(dialogo).getByText('Carregando ações…')).toBeTruthy();
        await act(async () => {
            detalhe.liberar(json(200, DETALHE_ANA));
            await Promise.resolve();
        });
        await waitFor(async () => {
            expect(await acoesDoDialogo()).toEqual([
                'Trocar perfil',
                'Bloquear',
                'Desativar',
                'Redefinir senha',
                'Encerrar sessões',
            ]);
        });
        expect(simulado.chamadasDe(ROTAS_CONTAS.detalhe(ID_ANA))).toHaveLength(1);
        expect(caminhoAtual()).toBe('/contas');
    });

    it('sem ações disponíveis: "Nenhuma ação disponível para esta conta."', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA])))
            .responder(
                ROTAS_CONTAS.detalhe(ID_ANA),
                json(200, { ...DETALHE_ANA, availableActions: [] }),
            );
        await abrirLista(simulado);

        // Act
        const dialogo = await abrirAcoes(ANA.displayName);

        // Assert
        expect(
            await within(dialogo).findByText('Nenhuma ação disponível para esta conta.'),
        ).toBeTruthy();
    });

    it('falha ao ler as ações: mensagem no diálogo e "Tentar de novo" manual recupera', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA])))
            .responder(ROTAS_CONTAS.detalhe(ID_ANA), problema(503, 'DEPENDENCY_UNAVAILABLE'))
            .responder(ROTAS_CONTAS.detalhe(ID_ANA), json(200, DETALHE_ANA));
        await abrirLista(simulado);
        const dialogo = await abrirAcoes(ANA.displayName);
        const alerta = await within(dialogo).findByRole('alert', {
            name: (_nome, elemento) => elemento.textContent !== '',
        });
        expect(within(alerta).getByText(TRACE_ID)).toBeTruthy();

        // Act
        await userEvent.click(within(alerta).getByRole('button', { name: 'Tentar de novo' }));

        // Assert
        expect(await acoesDoDialogo()).toContain('Bloquear');
        expect(simulado.chamadasDe(ROTAS_CONTAS.detalhe(ID_ANA))).toHaveLength(2);
    });

    it('bloquear pela lista: escolher, motivo e um clique; aviso, lista relida e nenhuma navegação', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .sempre(ROTAS_CONTAS.lista(), () => json(200, pagina([ANA, BRUNO])))
            .responder(ROTAS_CONTAS.detalhe(ID_ANA), json(200, DETALHE_ANA))
            .responder(
                ROTAS_CONTAS.comando(ID_ANA, 'block'),
                json(200, { ...DETALHE_ANA, status: 'blocked', availableActions: ['unblock'] }),
            );
        await abrirLista(simulado);
        await screen.findByRole('link', { name: ANA.displayName });
        await escolherAcao(ANA.displayName, 'Bloquear');
        await userEvent.selectOptions(screen.getByLabelText('Motivo do bloqueio'), 'Afastamento');

        // Act
        await userEvent.click(
            within(screen.getByRole('dialog')).getByRole('button', { name: 'Bloquear' }),
        );

        // Assert
        expect(await avisoSucesso('Conta bloqueada.')).toBeTruthy();
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).toBeNull();
        });
        expect(caminhoAtual()).toBe('/contas');
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, 'block'))[0]?.corpo).toBe(
            JSON.stringify({ reason: 'leave' }),
        );
        await waitFor(() => {
            expect(simulado.chamadasDe(ROTAS_CONTAS.lista())).toHaveLength(2);
        });
        expect(document.activeElement).toBe(
            screen.getByRole('button', { name: `Ações da conta de ${ANA.displayName}` }),
        );
    });

    it('desbloquear pela lista: escolher envia na hora, sem segundo passo de escolha', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .sempre(ROTAS_CONTAS.lista(), () => json(200, pagina([ANA, BRUNO])))
            .responder(ROTAS_CONTAS.detalhe(ID_BRUNO), json(200, DETALHE_BRUNO))
            .responder(
                ROTAS_CONTAS.comando(ID_BRUNO, 'unblock'),
                json(200, { ...DETALHE_BRUNO, status: 'active', availableActions: ['block'] }),
            );
        await abrirLista(simulado);
        await screen.findByRole('link', { name: BRUNO.displayName });

        // Act
        await escolherAcao(BRUNO.displayName, 'Desbloquear');

        // Assert
        expect(await avisoSucesso('Conta desbloqueada.')).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_BRUNO, 'unblock'))).toHaveLength(1);
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).toBeNull();
        });
        expect(caminhoAtual()).toBe('/contas');
    });

    it('a conta sai da lista filtrada depois da ação: o foco vai ao título da tela', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista('status=blocked'), json(200, pagina([BRUNO])))
            .responder(ROTAS_CONTAS.lista('status=blocked'), json(200, pagina([])))
            .responder(ROTAS_CONTAS.detalhe(ID_BRUNO), json(200, DETALHE_BRUNO))
            .responder(
                ROTAS_CONTAS.comando(ID_BRUNO, 'unblock'),
                json(200, { ...DETALHE_BRUNO, status: 'active', availableActions: ['block'] }),
            );
        await abrirLista(simulado, '/contas?situacao=bloqueada');
        await screen.findByRole('link', { name: BRUNO.displayName });

        // Act
        await escolherAcao(BRUNO.displayName, 'Desbloquear');

        // Assert
        expect(await screen.findByText('Nenhuma conta encontrada')).toBeTruthy();
        await waitFor(() => {
            expect(document.activeElement).toBe(
                screen.getByRole('heading', { name: 'Contas', level: 1 }),
            );
        });
    });

    it('Esc fecha o diálogo e devolve o foco ao botão "Ações" da conta', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.lista(), json(200, pagina([ANA, BRUNO])))
            .responder(ROTAS_CONTAS.detalhe(ID_ANA), json(200, DETALHE_ANA));
        await abrirLista(simulado);
        const dialogo = await abrirAcoes(ANA.displayName);
        await acoesDoDialogo();
        const esc = new Event('cancel', { cancelable: true });

        // Act
        act(() => {
            dialogo.dispatchEvent(esc);
        });

        // Assert
        expect(screen.queryByRole('dialog')).toBeNull();
        expect(document.activeElement).toBe(
            screen.getByRole('button', { name: `Ações da conta de ${ANA.displayName}` }),
        );
    });

    it('própria conta: sem botão "Ações" na linha dela', async () => {
        // Arrange
        const propria: AccountSummary = {
            ...ANA,
            id: ADMINISTRADOR.id,
            displayName: ADMINISTRADOR.displayName,
            email: ADMINISTRADOR.email,
        };
        const simulado = simularSessaoAdministrador().responder(
            ROTAS_CONTAS.lista(),
            json(200, pagina([propria, BRUNO])),
        );

        // Act
        await abrirLista(simulado);
        await screen.findByRole('link', { name: BRUNO.displayName });

        // Assert
        expect(
            screen.queryByRole('button', {
                name: `Ações da conta de ${ADMINISTRADOR.displayName}`,
            }),
        ).toBeNull();
        expect(
            screen.getByRole('button', { name: `Ações da conta de ${BRUNO.displayName}` }),
        ).toBeTruthy();
    });
});

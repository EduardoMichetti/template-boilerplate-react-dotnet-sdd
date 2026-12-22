import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeAll, beforeEach, describe, expect, it } from 'vitest';
import { adiada, json, problema, TRACE_ID, type FetchSimulado } from '../../api/simulacaoFetch';
import type { AccountDetail } from '../../api/tipos';
import {
    caminhoAtual,
    montarAplicacao,
    precarregarTelasSobDemanda,
} from '../../app/aplicacaoTeste';
import { vigiarArmazenamento } from '../../preparacaoTestes';
import { erroDoCampo, valorDoCampo } from '../settings/apoioTestesSettings';
import {
    abrirAcoes,
    acoesDoDialogo,
    ADMINISTRADOR,
    DETALHE_ANA,
    escolherAcao,
    ID_ANA,
    ROTAS_CONTAS,
    simularSessaoAdministrador,
} from './apoioTestesContas';

const NOME = DETALHE_ANA.displayName;
const SENHA = 'Provisoria#2026x';

async function abrirDetalhe(
    detalhe: AccountDetail = DETALHE_ANA,
    preparar: (simulado: FetchSimulado) => FetchSimulado = (s) => s,
) {
    const simulado = preparar(
        simularSessaoAdministrador().sempre(ROTAS_CONTAS.detalhe(detalhe.id), () =>
            json(200, detalhe),
        ),
    );
    const montado = montarAplicacao(simulado, `/contas/${detalhe.id}`);
    await screen.findByRole('heading', { name: detalhe.displayName, level: 1 });
    return montado;
}

function avisoSucesso(texto: string) {
    return screen.findByRole('status', {
        name: (_nome, elemento) => elemento.textContent.includes(texto),
    });
}

function dialogo(): HTMLElement {
    return screen.getByRole('dialog');
}

describe('TelaDetalheConta — dados e ações oferecidas', () => {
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

    it('mostra os dados do item e os do detalhe (bloqueio, desativação, provisória, primeiro acesso, alteração)', async () => {
        // Arrange
        const detalhe: AccountDetail = {
            ...DETALHE_ANA,
            status: 'deactivated',
            administrativeBlock: true,
            blockReason: 'suspectedMisuse',
            passwordStatus: 'provisional',
            provisionalPasswordExpiresAt: '2026-12-22T15:00:00Z',
            firstAccessCompleted: false,
            availableActions: ['reactivate'],
        };

        // Act
        await abrirDetalhe(detalhe);

        // Assert
        const dados = screen.getByRole('region', { name: 'Dados da conta' });
        const linhas = Object.fromEntries(
            within(dados)
                .getAllByRole('term')
                .map((termo) => [termo.textContent, termo.nextElementSibling?.textContent]),
        );
        expect(linhas).toEqual({
            'E-mail': DETALHE_ANA.email,
            Perfil: 'Usuário',
            Situação: 'Desativada',
            'Bloqueio administrativo': 'Sim — Suspeita de uso indevido',
            Desativação: 'Definida pelo procedimento restrito',
            'Senha provisória': 'Pendente, vale até 22/12/2026 12:00',
            'Primeiro acesso': 'Ainda não fez',
            'Criada em': '01/12/2026',
            'Último acesso': '15/12/2026',
            'Última alteração': '15/12/2026 10:00',
        });
    });

    it('"Ações" abre o diálogo só com as ações de availableActions, na ordem do servidor, foco em "Fechar"', async () => {
        // Arrange
        const { simulado } = await abrirDetalhe();
        const gatilho = screen.getByRole('button', { name: `Ações da conta de ${NOME}` });
        expect(gatilho.textContent).toBe('Ações');
        expect(gatilho.getAttribute('aria-haspopup')).toBe('dialog');

        // Act
        const dialogo = await abrirAcoes(NOME);

        // Assert
        expect(document.activeElement).toBe(
            within(dialogo).getByRole('button', { name: 'Fechar' }),
        );
        expect(simulado.chamadasDe(ROTAS_CONTAS.detalhe(ID_ANA))).toHaveLength(1);
        expect(await acoesDoDialogo()).toEqual([
            'Trocar perfil',
            'Bloquear',
            'Desativar',
            'Redefinir senha',
            'Encerrar sessões',
        ]);
    });

    it('conta de suporte: só bloquear, desbloquear e desativar, com o selo "Suporte"', async () => {
        // Arrange
        const suporte: AccountDetail = {
            ...DETALHE_ANA,
            isSupport: true,
            profile: { code: 'administrador', name: 'Administrador' },
            availableActions: ['block', 'unblock', 'deactivate'],
        };
        await abrirDetalhe(suporte);

        // Act
        await abrirAcoes(NOME);

        // Assert
        expect(await acoesDoDialogo()).toEqual(['Bloquear', 'Desbloquear', 'Desativar']);
        expect(screen.getByText('Suporte')).toBeTruthy();
    });

    it('própria conta: sem ações e com o caminho para "Minha conta"', async () => {
        // Arrange
        const propria: AccountDetail = {
            ...DETALHE_ANA,
            id: ADMINISTRADOR.id,
            displayName: ADMINISTRADOR.displayName,
            availableActions: [],
        };

        // Act
        await abrirDetalhe(propria);

        // Assert
        expect(screen.queryByRole('button', { name: /^Ações da conta de/ })).toBeNull();
        expect(screen.getByText(/Para alterar a sua conta, use/).textContent).toBe(
            'Para alterar a sua conta, use Minha conta.',
        );
        expect(screen.getByRole('link', { name: 'Minha conta' }).getAttribute('href')).toBe(
            '/minha-conta',
        );
    });

    it('sem nenhuma ação disponível: nenhum botão "Ações"', async () => {
        // Arrange / Act
        await abrirDetalhe({ ...DETALHE_ANA, availableActions: [] });

        // Assert
        expect(screen.queryByRole('button', { name: /^Ações da conta de/ })).toBeNull();
    });

    it('404 → "Conta não encontrada" com link para a lista', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador().responder(
            ROTAS_CONTAS.detalhe(ID_ANA),
            problema(404, 'CONTA_NAO_ENCONTRADA'),
        );

        // Act
        montarAplicacao(simulado, `/contas/${ID_ANA}`);

        // Assert
        expect(
            await screen.findByRole('heading', { name: 'Conta não encontrada', level: 1 }),
        ).toBeTruthy();
        expect(screen.getByRole('link', { name: 'Voltar para Contas' }).getAttribute('href')).toBe(
            '/contas',
        );
    });

    it('id fora do formato → "Conta não encontrada" sem consultar a API', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador();

        // Act
        montarAplicacao(simulado, '/contas/nao-e-um-id');

        // Assert
        expect(
            await screen.findByRole('heading', { name: 'Conta não encontrada', level: 1 }),
        ).toBeTruthy();
        expect(simulado.rotas().filter((rota) => rota.includes('/api/v1/accounts'))).toEqual([]);
    });

    it('503 na leitura → mensagem com referência e "Tentar de novo" manual', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.detalhe(ID_ANA), problema(503, 'DEPENDENCY_UNAVAILABLE'))
            .responder(ROTAS_CONTAS.detalhe(ID_ANA), json(200, DETALHE_ANA));
        montarAplicacao(simulado, `/contas/${ID_ANA}`);
        const alerta = await screen.findByRole('alert');
        expect(within(alerta).getByText(TRACE_ID)).toBeTruthy();

        // Act
        await userEvent.click(within(alerta).getByRole('button', { name: 'Tentar de novo' }));

        // Assert
        expect(await screen.findByRole('heading', { name: NOME, level: 1 })).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.detalhe(ID_ANA))).toHaveLength(2);
    });
});

describe('TelaDetalheConta — cada ação no diálogo', () => {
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

    it('corrigir dados: passo com nome e e-mail, envia só o que mudou, fecha e atualiza pela resposta', async () => {
        // Arrange
        const corrigida = { ...DETALHE_ANA, displayName: 'Ana Souza', availableActions: [] };
        const { simulado } = await abrirDetalhe(
            { ...DETALHE_ANA, firstAccessCompleted: false, availableActions: ['correctData'] },
            (s) => s.responder(ROTAS_CONTAS.corrigir(ID_ANA), json(200, corrigida)),
        );
        await escolherAcao(NOME, 'Corrigir dados');
        expect(dialogo().getAttribute('aria-labelledby')).not.toBeNull();
        expect(screen.getByRole('dialog', { name: `Corrigir dados de ${NOME}` })).toBeTruthy();
        expect(document.activeElement).toBe(screen.getByLabelText('Nome de exibição'));
        expect(valorDoCampo('E-mail de login')).toBe(DETALHE_ANA.email);

        // Act
        await userEvent.clear(screen.getByLabelText('Nome de exibição'));
        await userEvent.type(screen.getByLabelText('Nome de exibição'), 'Ana Souza');
        await userEvent.click(screen.getByRole('button', { name: 'Salvar correção' }));

        // Assert
        expect(await avisoSucesso('Dados corrigidos.')).toBeTruthy();
        expect(await screen.findByRole('heading', { name: 'Ana Souza', level: 1 })).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.corrigir(ID_ANA))[0]?.corpo).toBe(
            JSON.stringify({ displayName: 'Ana Souza' }),
        );
        expect(simulado.chamadasDe(ROTAS_CONTAS.detalhe(ID_ANA))).toHaveLength(1);
        expect(screen.queryByRole('dialog')).toBeNull();
        expect(caminhoAtual()).toBe(`/contas/${ID_ANA}`);
    });

    it('corrigir dados com e-mail de outra conta → erro no campo e-mail, diálogo continua no passo', async () => {
        // Arrange
        await abrirDetalhe(
            { ...DETALHE_ANA, firstAccessCompleted: false, availableActions: ['correctData'] },
            (s) =>
                s.responder(
                    ROTAS_CONTAS.corrigir(ID_ANA),
                    problema(409, 'CONTA_EMAIL_JA_CADASTRADO'),
                ),
        );
        await escolherAcao(NOME, 'Corrigir dados');

        // Act
        await userEvent.clear(screen.getByLabelText('E-mail de login'));
        await userEvent.type(screen.getByLabelText('E-mail de login'), 'bruno@exemplo.com');
        await userEvent.click(screen.getByRole('button', { name: 'Salvar correção' }));

        // Assert
        await waitFor(() => {
            expect(erroDoCampo('E-mail de login')).toBe(
                'Já existe uma conta com este e-mail nesta empresa (inclusive desativada).',
            );
        });
        expect(screen.getByRole('dialog', { name: `Corrigir dados de ${NOME}` })).toBeTruthy();
    });

    it('trocar perfil: perfis atribuíveis, consequência no passo e um clique envia', async () => {
        // Arrange
        const trocada = {
            ...DETALHE_ANA,
            profile: { code: 'administrador', name: 'Administrador' },
        };
        const { simulado } = await abrirDetalhe(DETALHE_ANA, (s) =>
            s.responder(ROTAS_CONTAS.comando(ID_ANA, 'change-profile'), json(200, trocada)),
        );
        await escolherAcao(NOME, 'Trocar perfil');
        const passo = screen.getByRole('dialog', { name: `Trocar o perfil de ${NOME}` });
        const novoPerfil = await within(passo).findByLabelText('Novo perfil');
        await waitFor(() => {
            expect(
                within(novoPerfil)
                    .getAllByRole('option')
                    .map((opcao) => opcao.textContent),
            ).toEqual(['Administrador', 'Usuário']);
        });
        expect(passo.textContent).toContain(`As sessões de ${NOME} serão encerradas.`);

        // Act
        await userEvent.selectOptions(novoPerfil, 'Administrador');
        await userEvent.click(within(passo).getByRole('button', { name: 'Trocar perfil' }));

        // Assert
        expect(await avisoSucesso('Perfil trocado.')).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, 'change-profile'))[0]?.corpo).toBe(
            JSON.stringify({ profile: 'administrador' }),
        );
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).toBeNull();
        });
        const dados = screen.getByRole('region', { name: 'Dados da conta' });
        expect(within(dados).getByText('Administrador')).toBeTruthy();
    });

    it.each([
        [
            'Bloquear',
            'Motivo do bloqueio',
            'block',
            `Bloquear ${NOME}`,
            'As sessões serão encerradas e a pessoa não poderá entrar até ser desbloqueada.',
            'Conta bloqueada.',
        ],
        [
            'Desativar',
            'Motivo da desativação',
            'deactivate',
            `Desativar ${NOME}`,
            'As sessões serão encerradas. O e-mail continua reservado; para voltar, reative a conta.',
            'Conta desativada.',
        ],
    ] as const)(
        '%s: motivo obrigatório, consequência no passo e um clique com o motivo envia',
        async (rotulo, campoMotivo, sufixo, titulo, consequencia, aviso) => {
            // Arrange
            const { simulado } = await abrirDetalhe(DETALHE_ANA, (s) =>
                s.responder(ROTAS_CONTAS.comando(ID_ANA, sufixo), json(200, DETALHE_ANA)),
            );
            await escolherAcao(NOME, rotulo);
            const passo = screen.getByRole('dialog', { name: titulo });
            expect(passo.textContent).toContain(consequencia);
            expect(document.activeElement).toBe(screen.getByLabelText(campoMotivo));
            await userEvent.click(within(passo).getByRole('button', { name: rotulo }));
            await waitFor(() => {
                expect(erroDoCampo(campoMotivo)).toBe('Escolha o motivo.');
            });
            expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, sufixo))).toHaveLength(0);

            // Act
            await userEvent.selectOptions(screen.getByLabelText(campoMotivo), 'Afastamento');
            await userEvent.click(within(passo).getByRole('button', { name: rotulo }));

            // Assert
            expect(await avisoSucesso(aviso)).toBeTruthy();
            expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, sufixo))[0]?.corpo).toBe(
                JSON.stringify({ reason: 'leave' }),
            );
            await waitFor(() => {
                expect(screen.queryByRole('dialog')).toBeNull();
            });
        },
    );

    it('desbloquear: escolher no diálogo envia na hora, sem segundo passo, e devolve o foco a "Ações"', async () => {
        // Arrange
        const { simulado } = await abrirDetalhe(
            {
                ...DETALHE_ANA,
                status: 'blocked',
                administrativeBlock: true,
                availableActions: ['unblock', 'endSessions'],
            },
            (s) => s.responder(ROTAS_CONTAS.comando(ID_ANA, 'unblock'), json(200, DETALHE_ANA)),
        );

        // Act
        await escolherAcao(NOME, 'Desbloquear');

        // Assert
        expect(await avisoSucesso('Conta desbloqueada.')).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, 'unblock'))).toHaveLength(1);
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).toBeNull();
        });
        expect(document.activeElement).toBe(
            screen.getByRole('button', { name: `Ações da conta de ${NOME}` }),
        );
    });

    it('reativar: senha provisória nova com confirmação, sem consequência a confirmar', async () => {
        // Arrange
        const { simulado } = await abrirDetalhe(
            { ...DETALHE_ANA, status: 'deactivated', availableActions: ['reactivate'] },
            (s) => s.responder(ROTAS_CONTAS.comando(ID_ANA, 'reactivate'), json(200, DETALHE_ANA)),
        );
        await escolherAcao(NOME, 'Reativar');
        expect(screen.getByRole('dialog', { name: `Reativar ${NOME}` })).toBeTruthy();

        // Act
        await userEvent.type(screen.getByLabelText('Senha provisória'), SENHA);
        await userEvent.type(screen.getByLabelText('Confirme a senha provisória'), SENHA);
        await userEvent.click(screen.getByRole('button', { name: 'Reativar' }));

        // Assert
        expect(await avisoSucesso('Conta reativada.')).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, 'reactivate'))[0]?.corpo).toBe(
            JSON.stringify({ password: SENHA }),
        );
    });

    it('redefinir senha: confirmação da senha conferida e consequência no passo; um clique envia', async () => {
        // Arrange
        const { simulado } = await abrirDetalhe(DETALHE_ANA, (s) =>
            s.responder(ROTAS_CONTAS.comando(ID_ANA, 'reset-password'), json(200, DETALHE_ANA)),
        );
        await escolherAcao(NOME, 'Redefinir senha');
        const passo = screen.getByRole('dialog', { name: `Redefinir a senha de ${NOME}` });
        expect(passo.textContent).toContain(
            'As sessões serão encerradas e a pessoa vai trocar a senha no próximo acesso.',
        );
        await userEvent.type(screen.getByLabelText('Senha provisória'), SENHA);
        await userEvent.type(screen.getByLabelText('Confirme a senha provisória'), 'Outra#2026xyz');
        await userEvent.click(within(passo).getByRole('button', { name: 'Redefinir senha' }));
        await waitFor(() => {
            expect(erroDoCampo('Confirme a senha provisória')).toBe(
                'A confirmação precisa ser igual à senha provisória.',
            );
        });

        // Act
        await userEvent.clear(screen.getByLabelText('Confirme a senha provisória'));
        await userEvent.type(screen.getByLabelText('Confirme a senha provisória'), SENHA);
        await userEvent.click(within(passo).getByRole('button', { name: 'Redefinir senha' }));

        // Assert
        expect(await avisoSucesso('Senha redefinida.')).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, 'reset-password'))[0]?.corpo).toBe(
            JSON.stringify({ password: SENHA }),
        );
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, 'reset-password'))).toHaveLength(1);
    });

    it('encerrar sessões: consequência e foco em "Voltar"; "Voltar" não envia e devolve o foco à ação', async () => {
        // Arrange
        const { simulado } = await abrirDetalhe(DETALHE_ANA, (s) =>
            s.responder(ROTAS_CONTAS.comando(ID_ANA, 'end-sessions'), json(200, DETALHE_ANA)),
        );
        await escolherAcao(NOME, 'Encerrar sessões');
        const passo = screen.getByRole('dialog', { name: `Encerrar as sessões de ${NOME}` });
        expect(passo.textContent).toContain(
            `Todas as sessões de ${NOME} serão encerradas. A pessoa precisará entrar de novo.`,
        );
        expect(document.activeElement).toBe(within(passo).getByRole('button', { name: 'Voltar' }));

        // Act
        await userEvent.click(within(passo).getByRole('button', { name: 'Voltar' }));

        // Assert
        expect(screen.getByRole('dialog', { name: `Ações da conta de ${NOME}` })).toBeTruthy();
        expect(document.activeElement).toBe(
            within(dialogo()).getByRole('button', { name: 'Encerrar sessões' }),
        );
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, 'end-sessions'))).toHaveLength(0);
        await userEvent.click(within(dialogo()).getByRole('button', { name: 'Encerrar sessões' }));
        await userEvent.click(within(dialogo()).getByRole('button', { name: 'Encerrar sessões' }));
        expect(await avisoSucesso('Sessões encerradas.')).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, 'end-sessions'))).toHaveLength(1);
    });

    it('"Fechar" e Esc descartam o passo e devolvem o foco ao botão "Ações"', async () => {
        // Arrange
        await abrirDetalhe();
        await escolherAcao(NOME, 'Bloquear');
        await userEvent.selectOptions(screen.getByLabelText('Motivo do bloqueio'), 'Afastamento');

        // Act
        await userEvent.click(within(dialogo()).getByRole('button', { name: 'Fechar' }));

        // Assert
        const gatilho = screen.getByRole('button', { name: `Ações da conta de ${NOME}` });
        expect(screen.queryByRole('dialog')).toBeNull();
        expect(document.activeElement).toBe(gatilho);
        await escolherAcao(NOME, 'Bloquear');
        expect(valorDoCampo('Motivo do bloqueio')).toBe('');
        const esc = new Event('cancel', { cancelable: true });
        act(() => {
            dialogo().dispatchEvent(esc);
        });
        expect(screen.queryByRole('dialog')).toBeNull();
        expect(document.activeElement).toBe(gatilho);
    });

    it('envio em andamento: "Enviando…", "Fechar" e a ação desabilitados até a resposta', async () => {
        // Arrange
        const resposta = adiada();
        await abrirDetalhe(DETALHE_ANA, (s) =>
            s.responder(ROTAS_CONTAS.comando(ID_ANA, 'end-sessions'), resposta.resposta),
        );
        await escolherAcao(NOME, 'Encerrar sessões');

        // Act
        await userEvent.click(within(dialogo()).getByRole('button', { name: 'Encerrar sessões' }));

        // Assert
        expect(await within(dialogo()).findByText('Enviando…')).toBeTruthy();
        expect(
            within(dialogo()).getByRole<HTMLButtonElement>('button', { name: 'Fechar' }).disabled,
        ).toBe(true);
        expect(
            within(dialogo()).getByRole<HTMLButtonElement>('button', { name: 'Encerrar sessões' })
                .disabled,
        ).toBe(true);
        await act(async () => {
            resposta.liberar(json(200, DETALHE_ANA));
            await Promise.resolve();
        });
        expect(await avisoSucesso('Sessões encerradas.')).toBeTruthy();
    });
});

describe('TelaDetalheConta — erros das ações dentro do diálogo', () => {
    beforeAll(async () => {
        await precarregarTelasSobDemanda();
    });

    async function encerrarSessoesCom(resposta: Response) {
        const montado = await abrirDetalhe(DETALHE_ANA, (s) =>
            s.responder(ROTAS_CONTAS.comando(ID_ANA, 'end-sessions'), resposta),
        );
        await escolherAcao(NOME, 'Encerrar sessões');
        await userEvent.click(within(dialogo()).getByRole('button', { name: 'Encerrar sessões' }));
        return montado;
    }

    function alertaAcao(): Promise<HTMLElement> {
        return within(dialogo()).findByRole('alert', {
            name: (_nome, elemento) => elemento.textContent !== '',
        });
    }

    it.each([
        [
            'CONTA_ALTERACAO_CONCORRENTE',
            'A conta mudou desde que a tela foi carregada. Confira e tente de novo.',
        ],
        ['CONTA_SITUACAO_JA_APLICADA', 'A conta já está nessa situação. A tela foi atualizada.'],
        ['CONTA_DESATIVADA', 'A conta está desativada. A tela foi atualizada.'],
    ])(
        '409 %s → "%s", detalhe relido e o diálogo volta ao passo 1 com as ações novas',
        async (codigo, mensagem) => {
            // Arrange
            const desativada: AccountDetail = {
                ...DETALHE_ANA,
                status: 'deactivated',
                availableActions: ['reactivate'],
            };
            const simulado = simularSessaoAdministrador()
                .responder(ROTAS_CONTAS.detalhe(ID_ANA), json(200, DETALHE_ANA))
                .responder(ROTAS_CONTAS.detalhe(ID_ANA), json(200, desativada))
                .responder(ROTAS_CONTAS.comando(ID_ANA, 'end-sessions'), problema(409, codigo));
            montarAplicacao(simulado, `/contas/${ID_ANA}`);
            await screen.findByRole('heading', { name: NOME, level: 1 });
            await escolherAcao(NOME, 'Encerrar sessões');

            // Act
            await userEvent.click(
                within(dialogo()).getByRole('button', { name: 'Encerrar sessões' }),
            );

            // Assert
            expect((await alertaAcao()).textContent).toBe(mensagem);
            await waitFor(async () => {
                expect(await acoesDoDialogo()).toEqual(['Reativar']);
            });
            expect(screen.getByRole('dialog', { name: `Ações da conta de ${NOME}` })).toBeTruthy();
            expect(simulado.chamadasDe(ROTAS_CONTAS.detalhe(ID_ANA))).toHaveLength(2);
        },
    );

    it('409 CONTA_ULTIMO_ADMINISTRADOR → mensagem no passo, que continua aberto', async () => {
        // Arrange
        const administradora: AccountDetail = {
            ...DETALHE_ANA,
            profile: { code: 'administrador', name: 'Administrador' },
        };
        await abrirDetalhe(administradora, (s) =>
            s.responder(
                ROTAS_CONTAS.comando(ID_ANA, 'change-profile'),
                problema(409, 'CONTA_ULTIMO_ADMINISTRADOR'),
            ),
        );
        await escolherAcao(NOME, 'Trocar perfil');
        const novoPerfil = await screen.findByLabelText('Novo perfil');
        await waitFor(() => {
            expect(within(novoPerfil).getAllByRole('option')).toHaveLength(2);
        });
        await userEvent.selectOptions(novoPerfil, 'Usuário');

        // Act
        await userEvent.click(within(dialogo()).getByRole('button', { name: 'Trocar perfil' }));

        // Assert
        expect((await alertaAcao()).textContent).toBe(
            'A empresa precisa de ao menos um administrador ativo.',
        );
        expect(screen.getByRole('dialog', { name: `Trocar o perfil de ${NOME}` })).toBeTruthy();
    });

    it.each([
        ['CONTA_SUPORTE_PROTEGIDA', 'Esta ação não é permitida para a conta de suporte.'],
        ['CONTA_PROPRIA_ACAO_VEDADA', 'Para alterar a sua conta, use Minha conta.'],
        [
            'CONTA_ESCALADA_VEDADA',
            'Você não pode atribuir um perfil com permissões que você não tem.',
        ],
    ])('422 %s → mensagem da regra no passo, sem recarregar', async (codigo, mensagem) => {
        // Arrange / Act
        const { simulado } = await encerrarSessoesCom(problema(422, codigo));

        // Assert
        expect((await alertaAcao()).textContent).toBe(mensagem);
        expect(simulado.chamadasDe(ROTAS_CONTAS.detalhe(ID_ANA))).toHaveLength(1);
        expect(screen.getByRole('dialog', { name: `Encerrar as sessões de ${NOME}` })).toBeTruthy();
    });

    it('403 → aviso no diálogo, que continua aberto', async () => {
        // Arrange / Act
        await encerrarSessoesCom(problema(403, 'TENANT_ACCESS_DENIED'));

        // Assert
        expect((await alertaAcao()).textContent).toBe('Você não tem permissão para esta ação.');
        expect(screen.getByRole('dialog')).toBeTruthy();
    });

    it('404 → a tela passa a "Conta não encontrada" com link (detalhe relido)', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.detalhe(ID_ANA), json(200, DETALHE_ANA))
            .responder(ROTAS_CONTAS.detalhe(ID_ANA), problema(404, 'CONTA_NAO_ENCONTRADA'))
            .responder(
                ROTAS_CONTAS.comando(ID_ANA, 'end-sessions'),
                problema(404, 'CONTA_NAO_ENCONTRADA'),
            );
        montarAplicacao(simulado, `/contas/${ID_ANA}`);
        await screen.findByRole('heading', { name: NOME, level: 1 });
        await escolherAcao(NOME, 'Encerrar sessões');

        // Act
        await userEvent.click(within(dialogo()).getByRole('button', { name: 'Encerrar sessões' }));

        // Assert
        expect(
            await screen.findByRole('heading', { name: 'Conta não encontrada', level: 1 }),
        ).toBeTruthy();
        expect(screen.getByRole('link', { name: 'Voltar para Contas' })).toBeTruthy();
        expect(screen.queryByRole('dialog')).toBeNull();
    });

    it('429 → prazo de Retry-After no passo, sem reenvio e a ação bloqueada até o prazo', async () => {
        // Arrange
        const { simulado } = await abrirDetalhe(DETALHE_ANA, (s) =>
            s.responder(
                ROTAS_CONTAS.comando(ID_ANA, 'block'),
                problema(429, 'RATE_LIMITED', { 'Retry-After': '30' }),
            ),
        );
        await escolherAcao(NOME, 'Bloquear');
        await userEvent.selectOptions(screen.getByLabelText('Motivo do bloqueio'), 'Outro');

        // Act
        await userEvent.click(within(dialogo()).getByRole('button', { name: 'Bloquear' }));

        // Assert
        expect((await alertaAcao()).textContent).toBe(
            'Muitas ações em pouco tempo. Tente novamente em cerca de 1 minuto(s).',
        );
        expect(
            within(dialogo()).getByRole<HTMLButtonElement>('button', { name: 'Bloquear' }).disabled,
        ).toBe(true);
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, 'block'))).toHaveLength(1);
    });

    it('503 → mensagem com referência e "Tentar de novo" manual no diálogo, que reenvia a mesma ação', async () => {
        // Arrange
        const { simulado } = await encerrarSessoesCom(problema(503, 'DEPENDENCY_UNAVAILABLE'));
        simulado.responder(ROTAS_CONTAS.comando(ID_ANA, 'end-sessions'), json(200, DETALHE_ANA));
        const alerta = await alertaAcao();
        expect(alerta.textContent).toContain('Serviço indisponível no momento.');
        expect(within(alerta).getByText(TRACE_ID)).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, 'end-sessions'))).toHaveLength(1);

        // Act
        await userEvent.click(within(alerta).getByRole('button', { name: 'Tentar de novo' }));

        // Assert
        expect(await avisoSucesso('Sessões encerradas.')).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS_CONTAS.comando(ID_ANA, 'end-sessions'))).toHaveLength(2);
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).toBeNull();
        });
    });

    it('falha numa ação com senha limpa os campos de senha', async () => {
        // Arrange
        await abrirDetalhe(DETALHE_ANA, (s) =>
            s.responder(
                ROTAS_CONTAS.comando(ID_ANA, 'reset-password'),
                problema(422, 'CONTA_SUPORTE_PROTEGIDA'),
            ),
        );
        await escolherAcao(NOME, 'Redefinir senha');
        await userEvent.type(screen.getByLabelText('Senha provisória'), SENHA);
        await userEvent.type(screen.getByLabelText('Confirme a senha provisória'), SENHA);

        // Act
        await userEvent.click(within(dialogo()).getByRole('button', { name: 'Redefinir senha' }));

        // Assert
        expect((await alertaAcao()).textContent).toBe(
            'Esta ação não é permitida para a conta de suporte.',
        );
        expect(valorDoCampo('Senha provisória')).toBe('');
        expect(valorDoCampo('Confirme a senha provisória')).toBe('');
    });
});

import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeAll, beforeEach, describe, expect, it } from 'vitest';
import { json, problema, TRACE_ID } from '../../api/simulacaoFetch';
import {
    caminhoAtual,
    montarAplicacao,
    precarregarTelasSobDemanda,
} from '../../app/aplicacaoTeste';
import { vigiarArmazenamento } from '../../preparacaoTestes';
import { erroDoCampo, valorDoCampo } from '../settings/apoioTestesSettings';
import {
    DETALHE_ANA,
    ID_ANA,
    LER,
    ROTAS_CONTAS,
    simularSessaoAdministrador,
} from './apoioTestesContas';

const SENHA = 'Provisoria#2026x';

async function abrirCriacao(simulado = simularSessaoAdministrador()) {
    const montado = montarAplicacao(simulado, '/contas/nova');
    await screen.findByRole('heading', { name: 'Nova conta', level: 1 });
    return montado;
}

async function preencher(
    dados: Partial<Record<'nome' | 'email' | 'perfil' | 'senha' | 'confirmacao', string>> = {},
): Promise<void> {
    const valores = {
        nome: 'Ana Lima',
        email: 'ana@exemplo.com',
        perfil: 'Usuário',
        senha: SENHA,
        confirmacao: dados.senha ?? SENHA,
        ...dados,
    };
    if (valores.nome !== '') {
        await userEvent.type(screen.getByLabelText('Nome de exibição'), valores.nome);
    }
    if (valores.email !== '') {
        await userEvent.type(screen.getByLabelText('E-mail de login'), valores.email);
    }
    const perfil = screen.getByLabelText('Perfil');
    await waitFor(() => {
        expect(within(perfil).getAllByRole('option').length).toBeGreaterThan(1);
    });
    if (valores.perfil !== '') {
        await userEvent.selectOptions(perfil, valores.perfil);
    }
    if (valores.senha !== '') {
        await userEvent.type(screen.getByLabelText('Senha inicial'), valores.senha);
    }
    if (valores.confirmacao !== '') {
        await userEvent.type(screen.getByLabelText('Confirme a senha'), valores.confirmacao);
    }
}

async function enviar(): Promise<void> {
    await userEvent.click(screen.getByRole('button', { name: 'Criar conta' }));
}

function problemaCampos(errors: Record<string, string[]>): Response {
    return new Response(
        JSON.stringify({
            type: 'about:blank',
            title: 'Entrada inválida',
            status: 400,
            code: 'INPUT_INVALID',
            traceId: TRACE_ID,
            errors,
        }),
        { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
    );
}

describe('TelaCriarConta', () => {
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

    it('campos, perfis só atribuíveis, regras da senha e aviso dos 7 dias visíveis antes do envio', async () => {
        // Arrange / Act
        await abrirCriacao();

        // Assert
        const perfil = screen.getByLabelText<HTMLSelectElement>('Perfil');
        expect(perfil.tagName).toBe('SELECT');
        await waitFor(() => {
            expect(
                within(perfil)
                    .getAllByRole('option')
                    .map((opcao) => opcao.textContent),
            ).toEqual(['Selecione um perfil', 'Administrador', 'Usuário']);
        });
        expect(screen.getByLabelText('Nome de exibição')).toBeTruthy();
        expect(screen.getByLabelText('E-mail de login').getAttribute('type')).toBe('email');
        expect(screen.getByLabelText('Senha inicial').getAttribute('type')).toBe('password');
        expect(screen.getByLabelText('Confirme a senha').getAttribute('type')).toBe('password');
        expect(
            screen.getByText(
                'De 12 a 128 caracteres, com letra maiúscula, letra minúscula, número e símbolo.',
            ),
        ).toBeTruthy();
        expect(
            screen.getByText(
                'A pessoa vai trocar esta senha no primeiro acesso; ela vale por 7 dias. Entregue-a por um canal seguro.',
            ),
        ).toBeTruthy();
    });

    it('envio vazio → erros do esquema por campo, foco no primeiro e nada enviado', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador();
        await abrirCriacao(simulado);

        // Act
        await enviar();

        // Assert
        await waitFor(() => {
            expect(erroDoCampo('Nome de exibição')).toBe(
                'O nome de exibição deve ter de 1 a 120 caracteres.',
            );
        });
        expect(erroDoCampo('E-mail de login')).toBe(
            'O e-mail deve ter de 1 a 254 caracteres, no formato nome@dominio.',
        );
        expect(erroDoCampo('Perfil')).toBe('Escolha o perfil da conta.');
        expect(erroDoCampo('Senha inicial')).toBe('A senha deve ser informada.');
        await waitFor(() => {
            expect(document.activeElement).toBe(screen.getByLabelText('Nome de exibição'));
        });
        expect(simulado.chamadasDe(ROTAS_CONTAS.criar)).toHaveLength(0);
    });

    it.each([
        [
            { email: 'ana@exemplo' },
            'E-mail de login',
            'O e-mail deve ter de 1 a 254 caracteres, no formato nome@dominio.',
        ],
        [{ senha: 'Provisoria2026x' }, 'Senha inicial', 'A senha deve ter ao menos um símbolo.'],
        [{ senha: 'curta#A1' }, 'Senha inicial', 'A senha deve ter de 12 a 128 caracteres.'],
        [
            { confirmacao: 'Outra#Senha2026' },
            'Confirme a senha',
            'A confirmação precisa ser igual à senha.',
        ],
    ])('regra igual à do servidor: %o → erro em "%s"', async (dados, campo, mensagem) => {
        // Arrange
        const simulado = simularSessaoAdministrador();
        await abrirCriacao(simulado);
        await preencher(dados);

        // Act
        await enviar();

        // Assert
        await waitFor(() => {
            expect(erroDoCampo(campo)).toBe(mensagem);
        });
        expect(simulado.chamadasDe(ROTAS_CONTAS.criar)).toHaveLength(0);
    });

    it('sucesso → corpo do contrato aparado, aviso "Conta criada." e detalhe da conta nova', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador()
            .responder(ROTAS_CONTAS.criar, json(201, DETALHE_ANA))
            .sempre(ROTAS_CONTAS.detalhe(ID_ANA), () => json(200, DETALHE_ANA));
        await abrirCriacao(simulado);
        await preencher({ nome: '  Ana Lima  ', email: ' ana@exemplo.com ' });

        // Act
        await enviar();

        // Assert
        expect(
            await screen.findByRole('heading', { name: DETALHE_ANA.displayName, level: 1 }),
        ).toBeTruthy();
        expect(caminhoAtual()).toBe(`/contas/${ID_ANA}`);
        expect(simulado.chamadasDe(ROTAS_CONTAS.criar)[0]?.corpo).toBe(
            JSON.stringify({
                displayName: 'Ana Lima',
                email: 'ana@exemplo.com',
                profile: 'usuario',
                password: SENHA,
            }),
        );
        expect(simulado.chamadasDe(ROTAS_CONTAS.criar)[0]?.cabecalhos.get('X-CSRF-TOKEN')).toBe(
            'token-csrf',
        );
        expect(
            await screen.findByRole('status', {
                name: (_nome, elemento) => elemento.textContent.includes('Conta criada.'),
            }),
        ).toBeTruthy();
    });

    it('409 CONTA_EMAIL_JA_CADASTRADO → erro no e-mail, foco nele e senhas limpas', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador().responder(
            ROTAS_CONTAS.criar,
            problema(409, 'CONTA_EMAIL_JA_CADASTRADO'),
        );
        await abrirCriacao(simulado);
        await preencher();

        // Act
        await enviar();

        // Assert
        await waitFor(() => {
            expect(erroDoCampo('E-mail de login')).toBe(
                'Já existe uma conta com este e-mail nesta empresa (inclusive desativada).',
            );
        });
        await waitFor(() => {
            expect(document.activeElement).toBe(screen.getByLabelText('E-mail de login'));
        });
        expect(valorDoCampo('Senha inicial')).toBe('');
        expect(valorDoCampo('Confirme a senha')).toBe('');
        expect(valorDoCampo('E-mail de login')).toBe('ana@exemplo.com');
        expect(caminhoAtual()).toBe('/contas/nova');
    });

    it('400 INPUT_INVALID → erros do servidor no campo certo e senhas limpas', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador().responder(
            ROTAS_CONTAS.criar,
            problemaCampos({ password: ['A senha deve ter ao menos um símbolo.'] }),
        );
        await abrirCriacao(simulado);
        await preencher();

        // Act
        await enviar();

        // Assert
        await waitFor(() => {
            expect(erroDoCampo('Senha inicial')).toBe('A senha deve ter ao menos um símbolo.');
        });
        expect(valorDoCampo('Senha inicial')).toBe('');
    });

    it('422 CONTA_ESCALADA_VEDADA → mensagem da regra no campo perfil', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador().responder(
            ROTAS_CONTAS.criar,
            problema(422, 'CONTA_ESCALADA_VEDADA'),
        );
        await abrirCriacao(simulado);
        await preencher({ perfil: 'Administrador' });

        // Act
        await enviar();

        // Assert
        await waitFor(() => {
            expect(erroDoCampo('Perfil')).toBe(
                'Você não pode atribuir um perfil com permissões que você não tem.',
            );
        });
    });

    it('429 → aviso com o prazo, sem reenvio', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador().responder(
            ROTAS_CONTAS.criar,
            problema(429, 'RATE_LIMITED', { 'Retry-After': '90' }),
        );
        await abrirCriacao(simulado);
        await preencher();

        // Act
        await enviar();

        // Assert
        const alerta = await screen.findByRole('alert', {
            name: (_nome, elemento) => elemento.textContent !== '',
        });
        expect(alerta.textContent).toBe(
            'Muitas ações em pouco tempo. Tente novamente em cerca de 2 minuto(s).',
        );
        expect(
            screen.getByRole<HTMLButtonElement>('button', { name: 'Criar conta' }).disabled,
        ).toBe(true);
        expect(simulado.chamadasDe(ROTAS_CONTAS.criar)).toHaveLength(1);
    });

    it('sem foundation.accounts.manage → "Sem permissão", sem formulário', async () => {
        // Arrange
        const simulado = simularSessaoAdministrador([LER]);

        // Act
        montarAplicacao(simulado, '/contas/nova');

        // Assert
        expect(await screen.findByText('Sem permissão')).toBeTruthy();
        expect(screen.queryByLabelText('Nome de exibição')).toBeNull();
    });
});

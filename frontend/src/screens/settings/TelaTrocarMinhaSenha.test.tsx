import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeAll, beforeEach, describe, expect, it } from 'vitest';
import { json, problema, semConteudo, TRACE_ID } from '../../api/simulacaoFetch';
import {
    caminhoAtual,
    montarAplicacao,
    precarregarTelasSobDemanda,
    ROTAS,
    SENHA_ATUAL,
    SENHA_NOVA,
    simularSessaoA,
    TOKEN,
    USUARIO_A,
} from '../../app/aplicacaoTeste';
import { vigiarArmazenamento } from '../../preparacaoTestes';
import { enviarTrocaSenha, erroDoCampo, valorDoCampo } from './apoioTestesSettings';

const CAMPOS = ['Senha atual', 'Nova senha', 'Confirme a nova senha'];

function problemaComCampos(campos: Record<string, string[]>): Response {
    return new Response(
        JSON.stringify({
            type: 'about:blank',
            title: 'Entrada inválida',
            status: 400,
            code: 'INPUT_INVALID',
            traceId: TRACE_ID,
            errors: campos,
        }),
        { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
    );
}

async function abrirTela(respostaSenha?: Response) {
    const simulado = simularSessaoA().responder(ROTAS.token, json(200, TOKEN));
    if (respostaSenha !== undefined) {
        simulado.responder(ROTAS.senha, respostaSenha);
    }
    const montado = montarAplicacao(simulado, '/minha-conta/senha');
    await screen.findByRole('heading', { name: 'Trocar minha senha' });
    return montado;
}

function camposLimpos(): void {
    for (const rotulo of CAMPOS) {
        expect(valorDoCampo(rotulo)).toBe('');
    }
}

describe('TelaTrocarMinhaSenha', () => {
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

    it('mostra senha atual, nova e confirmação, com as regras visíveis antes do envio', async () => {
        // Arrange / Act
        await abrirTela();

        // Assert
        for (const rotulo of CAMPOS) {
            expect(screen.getByLabelText(rotulo).getAttribute('type')).toBe('password');
        }
        const nova = screen.getByLabelText('Nova senha');
        const ajuda = document.getElementById(nova.getAttribute('aria-describedby') ?? '');
        expect(ajuda?.textContent).toBe(
            'De 12 a 128 caracteres, com letra maiúscula, letra minúscula, número e símbolo.',
        );
        expect(screen.getByRole('banner')).toBeTruthy();
    });

    it.each([
        [
            'confirmação diferente',
            SENHA_NOVA,
            'Outra#2026abcd',
            'Confirme a nova senha',
            'A confirmação precisa ser igual à nova senha.',
        ],
        [
            'curta',
            'Curta#1a',
            'Curta#1a',
            'Nova senha',
            'A nova senha deve ter de 12 a 128 caracteres.',
        ],
        [
            'sem símbolo',
            'SemSimbolo2026',
            'SemSimbolo2026',
            'Nova senha',
            'A nova senha deve ter ao menos um símbolo.',
        ],
        [
            'sem maiúscula',
            'minuscula#2026',
            'minuscula#2026',
            'Nova senha',
            'A nova senha deve ter ao menos uma letra maiúscula.',
        ],
    ])(
        'validação igual à do servidor (%s): erro no campo e nada enviado',
        async (_caso, nova, confirmacao, campo, mensagem) => {
            // Arrange
            const { simulado } = await abrirTela();

            // Act
            await enviarTrocaSenha(SENHA_ATUAL, nova, confirmacao);

            // Assert
            await waitFor(() => {
                expect(erroDoCampo(campo)).toBe(mensagem);
            });
            expect(screen.getByLabelText(campo).getAttribute('aria-invalid')).toBe('true');
            expect(simulado.chamadasDe(ROTAS.senha)).toHaveLength(0);
        },
    );

    it('422 CONTA_SENHA_ATUAL_INCORRETA → "Senha atual incorreta." no campo senha atual, campos limpos', async () => {
        // Arrange
        await abrirTela(problema(422, 'CONTA_SENHA_ATUAL_INCORRETA'));

        // Act
        await enviarTrocaSenha('Errada#2026abc', SENHA_NOVA);

        // Assert
        await waitFor(() => {
            expect(erroDoCampo('Senha atual')).toBe('Senha atual incorreta.');
        });
        expect(screen.getByRole('alert').textContent).toBe('');
        camposLimpos();
    });

    it('422 CONTA_SENHA_IGUAL_ATUAL → erro no campo nova senha, campos limpos', async () => {
        // Arrange
        await abrirTela(problema(422, 'CONTA_SENHA_IGUAL_ATUAL'));

        // Act
        await enviarTrocaSenha(SENHA_NOVA, SENHA_NOVA);

        // Assert
        await waitFor(() => {
            expect(erroDoCampo('Nova senha')).toBe('A nova senha precisa ser diferente da atual.');
        });
        camposLimpos();
    });

    it('400 INPUT_INVALID → erros do servidor ligados aos campos', async () => {
        // Arrange
        await abrirTela(
            problemaComCampos({
                currentPassword: ['A senha atual deve ter de 1 a 128 caracteres.'],
                newPassword: ['A nova senha deve ter ao menos um dígito.'],
            }),
        );

        // Act
        await enviarTrocaSenha(SENHA_ATUAL, SENHA_NOVA);

        // Assert
        await waitFor(() => {
            expect(erroDoCampo('Nova senha')).toBe('A nova senha deve ter ao menos um dígito.');
        });
        expect(erroDoCampo('Senha atual')).toBe('A senha atual deve ter de 1 a 128 caracteres.');
        camposLimpos();
    });

    it('erro do servidor no campo some quando o campo muda', async () => {
        // Arrange
        await abrirTela(problema(422, 'CONTA_SENHA_ATUAL_INCORRETA'));
        await enviarTrocaSenha('Errada#2026abc', SENHA_NOVA);
        await waitFor(() => {
            expect(erroDoCampo('Senha atual')).toBe('Senha atual incorreta.');
        });

        // Act
        await userEvent.type(screen.getByLabelText('Senha atual'), 'x');

        // Assert
        expect(erroDoCampo('Senha atual')).toBeUndefined();
    });

    it('429 → prazo do Retry-After, botão desabilitado e campos limpos', async () => {
        // Arrange
        await abrirTela(problema(429, 'RATE_LIMITED', { 'Retry-After': '120' }));

        // Act
        await enviarTrocaSenha(SENHA_ATUAL, SENHA_NOVA);

        // Assert
        await waitFor(() => {
            expect(screen.getByRole('alert').textContent).toBe(
                'Muitas tentativas. Tente novamente em cerca de 2 minuto(s).',
            );
        });
        expect(
            screen.getByRole<HTMLButtonElement>('button', { name: 'Trocar senha' }).disabled,
        ).toBe(true);
        camposLimpos();
    });

    it('503 → indisponibilidade com referência copiável', async () => {
        // Arrange
        await abrirTela(problema(503, 'DEPENDENCY_UNAVAILABLE'));

        // Act
        await enviarTrocaSenha(SENHA_ATUAL, SENHA_NOVA);

        // Assert
        await waitFor(() => {
            expect(screen.getByRole('alert').textContent).toContain(
                'Serviço indisponível no momento. Tente novamente.',
            );
        });
        expect(screen.getByRole('alert').textContent).toContain(TRACE_ID);
    });

    it('sucesso voluntário → aviso "Senha trocada. As outras sessões foram encerradas." e permanece', async () => {
        // Arrange
        const { simulado } = await abrirTela(semConteudo());
        simulado.responder(ROTAS.me, json(200, USUARIO_A));

        // Act
        await enviarTrocaSenha(SENHA_ATUAL, SENHA_NOVA);

        // Assert
        const aviso = await screen.findByRole('status', {
            name: (_nome, elemento) =>
                elemento.textContent.includes('Senha trocada. As outras sessões foram encerradas.'),
        });
        expect(aviso).toBeTruthy();
        expect(caminhoAtual()).toBe('/minha-conta/senha');
        expect(simulado.chamadasDe(ROTAS.me)).toHaveLength(2);
        expect(simulado.chamadasDe(ROTAS.login)).toHaveLength(0);
        expect(screen.queryByRole('dialog', { name: 'Entre novamente' })).toBeNull();
        camposLimpos();
    });
});

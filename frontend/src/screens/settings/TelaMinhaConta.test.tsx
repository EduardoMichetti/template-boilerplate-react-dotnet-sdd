import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeAll, beforeEach, describe, expect, it } from 'vitest';
import { json, problema, TRACE_ID } from '../../api/simulacaoFetch';
import {
    caminhoAtual,
    montarAplicacao,
    precarregarTelasSobDemanda,
    ROTAS,
    simularSessaoA,
    TOKEN,
    USUARIO_A,
} from '../../app/aplicacaoTeste';
import { vigiarArmazenamento } from '../../preparacaoTestes';
import { erroDoCampo } from './apoioTestesSettings';

async function abrirTela(...respostas: Response[]) {
    const simulado = simularSessaoA().responder(ROTAS.token, json(200, TOKEN));
    if (respostas.length > 0) {
        simulado.responder(ROTAS.minhaConta, ...respostas);
    }
    const montado = montarAplicacao(simulado, '/minha-conta');
    await screen.findByRole('heading', { name: 'Minha conta' });
    return montado;
}

async function salvarNome(nome: string): Promise<void> {
    const campo = screen.getByLabelText('Nome');
    await userEvent.clear(campo);
    if (nome !== '') {
        await userEvent.type(campo, nome);
    }
    await userEvent.click(screen.getByRole('button', { name: 'Salvar' }));
}

describe('TelaMinhaConta', () => {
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

    it('nome editável, e-mail e perfil como texto (sem campo) e link "Trocar minha senha"', async () => {
        // Arrange / Act
        await abrirTela();

        // Assert
        expect(screen.getByLabelText<HTMLInputElement>('Nome').value).toBe(USUARIO_A.displayName);
        expect(screen.queryByRole('textbox', { name: /e-mail/i })).toBeNull();
        expect(screen.getByText(USUARIO_A.email).tagName).toBe('DD');
        expect(screen.getByText(USUARIO_A.profile.name)).toBeTruthy();
        expect(screen.getByRole('link', { name: 'Trocar minha senha' }).getAttribute('href')).toBe(
            '/minha-conta/senha',
        );
    });

    it('"Salvar" envia o nome aparado, atualiza o cabeçalho e avisa "Nome salvo."', async () => {
        // Arrange
        const atualizado = { ...USUARIO_A, displayName: 'Maria Souza' };
        const { simulado } = await abrirTela(json(200, atualizado));

        // Act
        await salvarNome('  Maria Souza  ');

        // Assert
        await waitFor(() => {
            expect(within(screen.getByRole('banner')).getByText('Maria Souza')).toBeTruthy();
        });
        expect(simulado.chamadasDe(ROTAS.minhaConta)[0]?.corpo).toBe(
            JSON.stringify({ displayName: 'Maria Souza' }),
        );
        expect(simulado.chamadasDe(ROTAS.minhaConta)[0]?.cabecalhos.get('X-CSRF-TOKEN')).toBe(
            'token-csrf',
        );
        expect(
            await screen.findByRole('status', {
                name: (_nome, elemento) => elemento.textContent.includes('Nome salvo.'),
            }),
        ).toBeTruthy();
        expect(caminhoAtual()).toBe('/minha-conta');
    });

    it('nome em branco → erro do esquema no campo e nada enviado', async () => {
        // Arrange
        const { simulado } = await abrirTela();

        // Act
        await salvarNome('   ');

        // Assert
        await waitFor(() => {
            expect(erroDoCampo('Nome')).toBe('O nome de exibição deve ter de 1 a 120 caracteres.');
        });
        expect(simulado.chamadasDe(ROTAS.minhaConta)).toHaveLength(0);
    });

    it('400 INPUT_INVALID → erro do servidor no campo nome', async () => {
        // Arrange
        await abrirTela(
            new Response(
                JSON.stringify({
                    type: 'about:blank',
                    title: 'Entrada inválida',
                    status: 400,
                    code: 'INPUT_INVALID',
                    traceId: TRACE_ID,
                    errors: { displayName: ['O nome de exibição deve ter de 1 a 120 caracteres.'] },
                }),
                { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
            ),
        );

        // Act
        await salvarNome('Maria Souza');

        // Assert
        await waitFor(() => {
            expect(erroDoCampo('Nome')).toBe('O nome de exibição deve ter de 1 a 120 caracteres.');
        });
    });

    it('409 CONTA_ALTERACAO_CONCORRENTE → mensagem geral para tentar de novo, cabeçalho sem mudança', async () => {
        // Arrange
        await abrirTela(problema(409, 'CONTA_ALTERACAO_CONCORRENTE'));

        // Act
        await salvarNome('Maria Souza');

        // Assert
        await waitFor(() => {
            expect(screen.getByRole('alert').textContent).toBe(
                'A conta foi alterada por outra operação. Tente de novo.',
            );
        });
        expect(within(screen.getByRole('banner')).queryByText('Maria Souza')).toBeNull();
    });
});

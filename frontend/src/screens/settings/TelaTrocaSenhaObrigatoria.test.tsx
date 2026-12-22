import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeAll, beforeEach, describe, expect, it } from 'vitest';
import { FetchSimulado, json, problema, semConteudo } from '../../api/simulacaoFetch';
import {
    caminhoAtual,
    CanalFalso,
    montarAplicacao,
    precarregarTelasSobDemanda,
    ROTAS,
    SENHA_ATUAL,
    SENHA_NOVA,
    TENANT,
    TOKEN,
    USUARIO_A_PROVISORIA,
} from '../../app/aplicacaoTeste';
import { vigiarArmazenamento } from '../../preparacaoTestes';
import { enviarTrocaSenha, erroDoCampo, valorDoCampo } from './apoioTestesSettings';

function provisoria(): FetchSimulado {
    return new FetchSimulado()
        .sempre(ROTAS.tenant, () => json(200, TENANT))
        .responder(ROTAS.me, json(200, USUARIO_A_PROVISORIA));
}

describe('TelaTrocaSenhaObrigatoria', () => {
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

    it('fora da casca: título com foco possível, empresa, conta, formulário com regras e "Sair"', async () => {
        // Arrange / Act
        montarAplicacao(provisoria(), '/minha-conta');

        // Assert
        const titulo = await screen.findByRole('heading', { name: 'Troque sua senha' });
        expect(titulo.getAttribute('tabindex')).toBe('-1');
        expect(caminhoAtual()).toBe('/trocar-senha');
        expect(screen.getAllByRole('main')).toHaveLength(1);
        expect(screen.queryByRole('banner')).toBeNull();
        expect(screen.getByLabelText('Senha atual')).toBeTruthy();
        expect(screen.getByText(/De 12 a 128 caracteres/)).toBeTruthy();
        expect(screen.getByRole('button', { name: 'Sair' })).toBeTruthy();
    });

    it('422 CONTA_SENHA_ATUAL_INCORRETA → erro no campo e campos limpos, sem sair da tela', async () => {
        // Arrange
        const simulado = provisoria()
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.senha, problema(422, 'CONTA_SENHA_ATUAL_INCORRETA'));
        montarAplicacao(simulado);
        await screen.findByRole('heading', { name: 'Troque sua senha' });

        // Act
        await enviarTrocaSenha('Errada#2026abc', SENHA_NOVA);

        // Assert
        await waitFor(() => {
            expect(erroDoCampo('Senha atual')).toBe('Senha atual incorreta.');
        });
        expect(valorDoCampo('Senha atual')).toBe('');
        expect(caminhoAtual()).toBe('/trocar-senha');
    });

    it('409 CONTA_SENHA_PROVISORIA_VENCIDA → refaz /me e passa à orientação de pedir nova senha', async () => {
        // Arrange
        const simulado = provisoria()
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.senha, problema(409, 'CONTA_SENHA_PROVISORIA_VENCIDA'))
            .responder(
                ROTAS.me,
                json(200, { ...USUARIO_A_PROVISORIA, passwordStatus: 'provisionalExpired' }),
            );
        montarAplicacao(simulado);
        await screen.findByRole('heading', { name: 'Troque sua senha' });

        // Act
        await enviarTrocaSenha(SENHA_ATUAL, SENHA_NOVA);

        // Assert
        expect(
            await screen.findByRole('heading', { name: 'Senha provisória vencida' }),
        ).toBeTruthy();
        expect(screen.queryByLabelText('Nova senha')).toBeNull();
    });

    it('"Sair" encerra a sessão e volta à entrada, avisando as outras abas', async () => {
        // Arrange
        const simulado = provisoria()
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.logout, semConteudo());
        montarAplicacao(simulado);
        await screen.findByRole('heading', { name: 'Troque sua senha' });

        // Act
        await userEvent.click(screen.getByRole('button', { name: 'Sair' }));

        // Assert
        expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS.logout)).toHaveLength(1);
        expect(CanalFalso.enviadas).toEqual([{ tipo: 'logout' }]);
    });
});

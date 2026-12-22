import { act, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { FetchSimulado, json, problema } from '../api/simulacaoFetch';
import { montarAplicacao, ROTAS, TENANT, TOKEN, USUARIO_A } from '../app/aplicacaoTeste';
import { DialogoNovaEntrada } from './DialogoNovaEntrada';

function Cenario({ aoSair }: { aoSair: () => void }) {
    const [aberto, definirAberto] = useState(false);
    return (
        <div>
            <button
                type="button"
                onClick={() => {
                    definirAberto(true);
                }}
            >
                Ação
            </button>
            <button
                type="button"
                onClick={() => {
                    definirAberto(false);
                }}
            >
                Fechar por fora
            </button>
            {aberto && (
                <DialogoNovaEntrada
                    nomeEmpresa="Empresa Exemplo"
                    aoEntrar={() => Promise.resolve(null)}
                    aoSair={() => {
                        aoSair();
                        definirAberto(false);
                    }}
                />
            )}
        </div>
    );
}

describe('DialogoNovaEntrada', () => {
    it('showModal, título associado, Esc bloqueado, campos vazios, foco no email e foco devolvido ao fechar', async () => {
        const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
        const aoSair = vi.fn();
        render(<Cenario aoSair={aoSair} />);
        const acao = screen.getByRole('button', { name: 'Ação' });

        await userEvent.click(acao);

        expect(showModal).toHaveBeenCalledTimes(1);
        const dialogo = screen.getByRole('dialog', { name: 'Entre novamente' });
        const titulo = document.getElementById(dialogo.getAttribute('aria-labelledby') ?? '');
        expect(titulo?.textContent).toBe('Entre novamente');
        expect(within(dialogo).getByText('Empresa Exemplo')).toBeTruthy();
        expect(
            within(dialogo).getByText('Sua sessão foi encerrada. Entre novamente para continuar.'),
        ).toBeTruthy();
        expect(within(dialogo).getByLabelText<HTMLInputElement>('Email').value).toBe('');
        expect(within(dialogo).getByLabelText<HTMLInputElement>('Senha').value).toBe('');
        expect(document.activeElement).toBe(within(dialogo).getByLabelText('Email'));

        const cancelar = new Event('cancel', { cancelable: true });
        act(() => {
            dialogo.dispatchEvent(cancelar);
        });
        expect(cancelar.defaultPrevented).toBe(true);
        expect(dialogo.hasAttribute('open')).toBe(true);

        await userEvent.click(within(dialogo).getByRole('button', { name: 'Sair' }));

        expect(aoSair).toHaveBeenCalledTimes(1);
        expect(screen.queryByRole('dialog')).toBeNull();
        expect(document.activeElement).toBe(acao);
    });
});

describe('DialogoNovaEntrada — senha provisória vencida', () => {
    it('401 AUTH_PASSWORD_EXPIRED no diálogo → orientação no próprio diálogo, que continua aberto', async () => {
        // Arrange
        const simulado = new FetchSimulado()
            .sempre(ROTAS.tenant, () => json(200, TENANT))
            .responder(ROTAS.me, json(200, USUARIO_A))
            .responder(ROTAS.contexto, problema(401, 'AUTH_REQUIRED'))
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.login, problema(401, 'AUTH_PASSWORD_EXPIRED'));
        montarAplicacao(simulado);
        const dialogo = await screen.findByRole('dialog', { name: 'Entre novamente' });
        const caixa = within(dialogo);
        await userEvent.type(caixa.getByLabelText('Email'), USUARIO_A.email);
        await userEvent.type(caixa.getByLabelText('Senha'), 'segredo');

        // Act
        await userEvent.click(caixa.getByRole('button', { name: 'Entrar' }));

        // Assert
        expect(
            await caixa.findByText(
                'Sua senha provisória venceu. Peça uma nova senha ao administrador da empresa.',
            ),
        ).toBeTruthy();
        expect(screen.getByRole('dialog', { name: 'Entre novamente' })).toBeTruthy();
        expect(caixa.queryByText(/Referência/)).toBeNull();
    });
});

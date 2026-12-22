// Apoio dos testes das telas de "settings". Só os testes importam este arquivo.
import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';

/** Texto do erro ligado ao campo por `aria-describedby` (id terminado em `-erro`). */
export function erroDoCampo(rotulo: string): string | undefined {
    const campo = screen.getByLabelText(rotulo);
    const id = (campo.getAttribute('aria-describedby') ?? '')
        .split(' ')
        .find((parte) => parte.endsWith('-erro'));
    return id === undefined ? undefined : (document.getElementById(id)?.textContent ?? undefined);
}

/** Valor atual de um campo pelo rótulo. */
export function valorDoCampo(rotulo: string): string {
    return screen.getByLabelText<HTMLInputElement>(rotulo).value;
}

/** Preenche senha atual, nova e confirmação e envia "Trocar senha". */
export async function enviarTrocaSenha(
    senhaAtual: string,
    novaSenha: string,
    confirmacao: string = novaSenha,
): Promise<void> {
    await userEvent.type(await screen.findByLabelText('Senha atual'), senhaAtual);
    await userEvent.type(screen.getByLabelText('Nova senha'), novaSenha);
    await userEvent.type(screen.getByLabelText('Confirme a nova senha'), confirmacao);
    await userEvent.click(screen.getByRole('button', { name: 'Trocar senha' }));
}

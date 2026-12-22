import * as z from 'zod';
import { esquemaPoliticaSenha } from '../settings/politicaSenha';

/**
 * Esquemas Zod dos formulários de contas, com as regras e mensagens de `RegrasFormatoConta`
 * no servidor. O servidor continua a barreira; aqui só se evita um envio que ele recusaria.
 */

const TAMANHO_MAXIMO_NOME = 120;
const TAMANHO_MAXIMO_EMAIL = 254;

export const MENSAGEM_NOME = `O nome de exibição deve ter de 1 a ${String(TAMANHO_MAXIMO_NOME)} caracteres.`;
export const MENSAGEM_EMAIL = `O e-mail deve ter de 1 a ${String(TAMANHO_MAXIMO_EMAIL)} caracteres, no formato nome@dominio.`;
export const MENSAGEM_PERFIL = 'Escolha o perfil da conta.';
export const MENSAGEM_MOTIVO = 'Escolha o motivo.';

/** Mesmo formato de `RegrasFormatoConta.EmailNoFormato`: sem espaços, um `@`, ponto no domínio. */
export function emailNoFormato(email: string): boolean {
    const aparado = email.trim();
    if (aparado.length === 0 || aparado.length > TAMANHO_MAXIMO_EMAIL || /\s/u.test(aparado)) {
        return false;
    }
    const arroba = aparado.indexOf('@');
    if (arroba <= 0 || arroba !== aparado.lastIndexOf('@') || arroba === aparado.length - 1) {
        return false;
    }
    const dominio = aparado.slice(arroba + 1);
    return dominio.indexOf('.') > 0 && !dominio.endsWith('.');
}

export const esquemaNome = z.string().refine((nome) => {
    const aparado = nome.trim();
    return aparado.length > 0 && aparado.length <= TAMANHO_MAXIMO_NOME;
}, MENSAGEM_NOME);

export const esquemaEmail = z.string().refine(emailNoFormato, MENSAGEM_EMAIL);

/** Senha e confirmação: a política com o rótulo do servidor e a confirmação igual. */
export function esquemaSenhaConfirmada(rotulo: string, mensagemConfirmacao: string) {
    return z
        .object({ senha: esquemaPoliticaSenha(rotulo), confirmacao: z.string() })
        .refine((valor) => valor.confirmacao === valor.senha, {
            path: ['confirmacao'],
            error: mensagemConfirmacao,
            when: () => true,
        });
}

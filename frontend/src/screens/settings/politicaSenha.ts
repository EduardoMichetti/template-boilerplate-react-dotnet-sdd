import * as z from 'zod';

const TAMANHO_MINIMO = 12;
const TAMANHO_MAXIMO = 128;

/** Tamanho máximo de qualquer senha aceita pelo servidor (`RegrasFormatoConta`). */
export const TAMANHO_MAXIMO_SENHA = TAMANHO_MAXIMO;

/** Regras da política de senha, mostradas antes do envio. */
export const REGRAS_SENHA = `De ${String(TAMANHO_MINIMO)} a ${String(TAMANHO_MAXIMO)} caracteres, com letra maiúscula, letra minúscula, número e símbolo.`;

/**
 * Política de senha com as mesmas regras e mensagens de `RegrasFormatoConta.PoliticaSenha` no
 * servidor, uma mensagem por vez: letras e dígitos pelas classes Unicode (`char.IsUpper`,
 * `IsLower`, `IsDigit`, `IsLetterOrDigit`). `rotulo` é o início das mensagens, como no servidor:
 * "A nova senha" (própria conta), "A senha" (criação), "A senha provisória" (reativar, redefinir).
 */
export function esquemaPoliticaSenha(rotulo: string) {
    const tamanho = `${rotulo} deve ter de ${String(TAMANHO_MINIMO)} a ${String(TAMANHO_MAXIMO)} caracteres.`;
    return z
        .string()
        .min(1, `${rotulo} deve ser informada.`)
        .min(TAMANHO_MINIMO, tamanho)
        .max(TAMANHO_MAXIMO, tamanho)
        .regex(/\p{Lu}/u, `${rotulo} deve ter ao menos uma letra maiúscula.`)
        .regex(/\p{Ll}/u, `${rotulo} deve ter ao menos uma letra minúscula.`)
        .regex(/\p{Nd}/u, `${rotulo} deve ter ao menos um dígito.`)
        .regex(/[^\p{L}\p{Nd}]/u, `${rotulo} deve ter ao menos um símbolo.`);
}

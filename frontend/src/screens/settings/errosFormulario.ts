import { ErroApi } from '../../api/categoriasErro';
import { ErroGravacaoNaoEnviada } from '../../api/ErroGravacaoNaoEnviada';

/**
 * Primeira mensagem de um campo do TanStack Form: o esquema Zod (Standard Schema) entrega
 * issues `{ message }`; os erros do servidor entram como texto em `errorMap.onServer`.
 */
export function mensagemCampo(erros: readonly unknown[]): string | undefined {
    for (const erro of erros) {
        if (typeof erro === 'string') {
            return erro;
        }
        if (typeof erro === 'object' && erro !== null && 'message' in erro) {
            const { message } = erro;
            if (typeof message === 'string') {
                return message;
            }
        }
    }
    return undefined;
}

/**
 * Erros de campo de um 400 `INPUT_INVALID` (chaves do contrato) traduzidos para os campos do
 * formulário. Chave fora do mapa (ex.: `$`, corpo inteiro) volta como `restante`.
 */
export function errosDeCampo<C extends string>(
    erro: ErroApi,
    mapa: Readonly<Record<string, C>>,
): { campos: Partial<Record<C, string>>; restante: boolean } {
    const campos: Partial<Record<C, string>> = {};
    let restante = false;
    for (const [chave, mensagens] of Object.entries(erro.errosCampos ?? {})) {
        const campo = mapa[chave];
        const mensagem = mensagens[0];
        if (campo === undefined || mensagem === undefined) {
            restante = true;
        } else {
            campos[campo] ??= mensagem;
        }
    }
    return { campos, restante: restante || Object.keys(campos).length === 0 };
}

/** Falha de envio como `ErroApi`; gravação negada por 401 vira sessão encerrada. */
export function comoErroEnvio(erro: unknown): ErroApi {
    if (erro instanceof ErroApi) {
        return erro;
    }
    if (erro instanceof ErroGravacaoNaoEnviada) {
        return new ErroApi({ categoria: 'sessaoEncerrada', status: 401 });
    }
    return new ErroApi({ categoria: 'erroInesperado' });
}

/**
 * Validadores de campo que só servem para o TanStack Form limpar o erro do servidor
 * (`errorMap.onServer`) quando o campo muda: sem nenhum validador no campo, ele não roda a
 * validação do campo e o erro antigo ficaria. As regras de verdade estão no esquema Zod do
 * formulário.
 */
export const LIMPAR_ERRO_SERVIDOR = { onChange: () => undefined };

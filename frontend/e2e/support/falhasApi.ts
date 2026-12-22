import { randomBytes } from 'node:crypto';
import type { Page, Route } from '@playwright/test';

/**
 * Falhas da API simuladas no E2E: `page.route` sobre `/api/v1/**` responde só
 * a chamada que casa com o padrão (`'PUT /api/v1/me/theme'` ou expressão regular sobre
 * "MÉTODO /caminho"), sem enviá-la ao servidor; as demais seguem para a stack real. Cada resposta
 * é Problem Details válido, com `traceId` de 32 hexadecimais. `limpar` remove a rota.
 */

const ROTAS_API = '**/api/v1/**';

export interface FalhaSimulada {
    /** Chamadas respondidas pela simulação até agora. */
    readonly respondidas: number;
    /** Remove a simulação (`page.unroute`). */
    limpar: () => Promise<void>;
}

type Padrao = string | RegExp;

function casa(padrao: Padrao, rota: Route): boolean {
    const requisicao = rota.request();
    const chamada = `${requisicao.method()} ${new URL(requisicao.url()).pathname}`;
    return typeof padrao === 'string' ? chamada === padrao : padrao.test(chamada);
}

async function simular(
    page: Page,
    padrao: Padrao,
    status: number,
    code: string,
    title: string,
    cabecalhos: Record<string, string> = {},
): Promise<FalhaSimulada> {
    let respondidas = 0;
    const tratar = async (rota: Route): Promise<void> => {
        if (!casa(padrao, rota)) {
            await rota.fallback();
            return;
        }
        respondidas += 1;
        await rota.fulfill({
            status,
            contentType: 'application/problem+json',
            headers: cabecalhos,
            body: JSON.stringify({
                type: 'about:blank',
                title,
                status,
                code,
                traceId: randomBytes(16).toString('hex'),
            }),
        });
    };
    await page.route(ROTAS_API, tratar);
    return {
        get respondidas() {
            return respondidas;
        },
        limpar: () => page.unroute(ROTAS_API, tratar),
    };
}

/** 503 `DEPENDENCY_UNAVAILABLE`. */
export function simularIndisponivel(page: Page, padrao: Padrao): Promise<FalhaSimulada> {
    return simular(page, padrao, 503, 'DEPENDENCY_UNAVAILABLE', 'Dependência indisponível');
}

/** 429 `RATE_LIMITED` com `Retry-After` em segundos. */
export function simularLimiteTaxa(
    page: Page,
    padrao: Padrao,
    segundos: number,
): Promise<FalhaSimulada> {
    return simular(page, padrao, 429, 'RATE_LIMITED', 'Muitas requisições', {
        'Retry-After': String(segundos),
    });
}

/** 409 com o código pedido (ex.: `CONTA_ALTERACAO_CONCORRENTE`). */
export function simularConflito(page: Page, padrao: Padrao, code: string): Promise<FalhaSimulada> {
    return simular(page, padrao, 409, code, 'Conflito');
}

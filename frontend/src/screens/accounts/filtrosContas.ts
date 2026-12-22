import type { AccountStatus, ParametrosListaContas } from '../../api/tipos';

/**
 * Filtros da lista de contas no endereço:
 * `?busca=&situacao=ativa|bloqueada|desativada&perfil=<codigo>&acesso=nunca|30|90&ordem=nome|acesso&pagina=N`.
 * Valor inválido vira o padrão, página inválida vira 1, mudar filtro volta à página 1.
 */

export type SituacaoFiltro = 'ativa' | 'bloqueada' | 'desativada';
export type AcessoFiltro = 'nunca' | '30' | '90';
export type OrdemFiltro = 'nome' | 'acesso';

export interface FiltrosContas {
    /** Texto da busca, aparado; vazio = sem busca. */
    busca: string;
    situacao: SituacaoFiltro | null;
    /** Código do perfil no formato do contrato; o servidor decide se existe. */
    perfil: string | null;
    acesso: AcessoFiltro | null;
    ordem: OrdemFiltro;
    pagina: number;
}

export const FILTROS_PADRAO: FiltrosContas = {
    busca: '',
    situacao: null,
    perfil: null,
    acesso: null,
    ordem: 'nome',
    pagina: 1,
};

/** Tamanho máximo da busca no contrato (`listAccounts`; também o `maxLength` do campo). */
export const TAMANHO_MAXIMO_BUSCA = 120;
// Demais limites do contrato.
const PAGINA_MAXIMA = 100_000;
const FORMATO_PERFIL = /^[a-z][a-z0-9-]{0,63}$/;
const FORMATO_PAGINA = /^[1-9]\d*$/;

const SITUACOES: Readonly<Record<SituacaoFiltro, AccountStatus>> = {
    ativa: 'active',
    bloqueada: 'blocked',
    desativada: 'deactivated',
};

const ACESSOS: Readonly<Record<AcessoFiltro, NonNullable<ParametrosListaContas['lastAccess']>>> = {
    nunca: 'never',
    '30': 'over30',
    '90': 'over90',
};

export const SITUACOES_FILTRO: readonly SituacaoFiltro[] = ['ativa', 'bloqueada', 'desativada'];
export const ACESSOS_FILTRO: readonly AcessoFiltro[] = ['nunca', '30', '90'];
export const ORDENS_FILTRO: readonly OrdemFiltro[] = ['nome', 'acesso'];

/** O valor, se for um dos permitidos; senão `null` (sem cast de texto para união). */
export function valorPermitido<T extends string>(
    valor: string | null,
    permitidos: readonly T[],
): T | null {
    return permitidos.find((permitido) => permitido === valor) ?? null;
}

/** Código de perfil no formato do contrato, ou `null`. */
export function perfilNoFormato(valor: string | null): string | null {
    return valor !== null && FORMATO_PERFIL.test(valor) ? valor : null;
}

/** Filtros normalizados a partir do endereço. */
export function lerFiltros(parametros: URLSearchParams): FiltrosContas {
    const busca = (parametros.get('busca') ?? '').trim();
    const pagina = parametros.get('pagina') ?? '';
    const numero = FORMATO_PAGINA.test(pagina) ? Number(pagina) : FILTROS_PADRAO.pagina;
    return {
        busca: busca.length <= TAMANHO_MAXIMO_BUSCA ? busca : FILTROS_PADRAO.busca,
        situacao: valorPermitido(parametros.get('situacao'), SITUACOES_FILTRO),
        perfil: perfilNoFormato(parametros.get('perfil')),
        acesso: valorPermitido(parametros.get('acesso'), ACESSOS_FILTRO),
        ordem: valorPermitido(parametros.get('ordem'), ORDENS_FILTRO) ?? FILTROS_PADRAO.ordem,
        pagina: numero <= PAGINA_MAXIMA ? numero : FILTROS_PADRAO.pagina,
    };
}

/** Endereço dos filtros: ordem fixa, sem os valores padrão. */
export function escreverFiltros(filtros: FiltrosContas): URLSearchParams {
    const parametros = new URLSearchParams();
    if (filtros.busca !== '') {
        parametros.set('busca', filtros.busca);
    }
    if (filtros.situacao !== null) {
        parametros.set('situacao', filtros.situacao);
    }
    if (filtros.perfil !== null) {
        parametros.set('perfil', filtros.perfil);
    }
    if (filtros.acesso !== null) {
        parametros.set('acesso', filtros.acesso);
    }
    if (filtros.ordem !== FILTROS_PADRAO.ordem) {
        parametros.set('ordem', filtros.ordem);
    }
    if (filtros.pagina !== FILTROS_PADRAO.pagina) {
        parametros.set('pagina', String(filtros.pagina));
    }
    return parametros;
}

/** Muda filtros e volta à primeira página. */
export function comFiltros(
    filtros: FiltrosContas,
    mudanca: Partial<Omit<FiltrosContas, 'pagina'>>,
): FiltrosContas {
    return { ...filtros, ...mudanca, pagina: FILTROS_PADRAO.pagina };
}

/** Muda só a página. */
export function comPagina(filtros: FiltrosContas, pagina: number): FiltrosContas {
    return { ...filtros, pagina };
}

/** Indica se algum filtro (além da ordem e da página) está aplicado. */
export function temFiltro(filtros: FiltrosContas): boolean {
    return (
        filtros.busca !== '' ||
        filtros.situacao !== null ||
        filtros.perfil !== null ||
        filtros.acesso !== null
    );
}

/** Parâmetros da API (nomes e valores do contrato). */
export function paraFiltrosApi(filtros: FiltrosContas): ParametrosListaContas {
    const api: ParametrosListaContas = {};
    if (filtros.busca !== '') {
        api.search = filtros.busca;
    }
    if (filtros.situacao !== null) {
        api.status = SITUACOES[filtros.situacao];
    }
    if (filtros.perfil !== null) {
        api.profile = filtros.perfil;
    }
    if (filtros.acesso !== null) {
        api.lastAccess = ACESSOS[filtros.acesso];
    }
    if (filtros.ordem === 'acesso') {
        api.sort = 'lastAccess';
    }
    if (filtros.pagina !== FILTROS_PADRAO.pagina) {
        api.page = filtros.pagina;
    }
    return api;
}

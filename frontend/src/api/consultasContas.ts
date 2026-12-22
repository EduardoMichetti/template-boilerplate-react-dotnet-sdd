import { keepPreviousData, queryOptions, useMutation, useQueryClient } from '@tanstack/react-query';
import { ErroApi } from './categoriasErro';
import type { ClienteApi, ComandoConta } from './ClienteApi';
import { useClienteApi } from './contextoClienteApi';
import type { AccountDetail, CreateAccountRequest, ParametrosListaContas } from './tipos';

const PAGINA_PADRAO = 1;
const ORDEM_PADRAO = 'name';

/**
 * Forma canônica dos parâmetros da lista: sem chaves `undefined`, sem busca vazia e sem
 * os valores padrão do servidor (ordem por nome, página 1). A mesma visão gera a mesma chave e o
 * mesmo endereço da API.
 */
export function normalizarFiltrosLista(filtros: ParametrosListaContas): ParametrosListaContas {
    const normalizados: ParametrosListaContas = {};
    const busca = filtros.search?.trim();
    if (busca !== undefined && busca !== '') {
        normalizados.search = busca;
    }
    if (filtros.status !== undefined) {
        normalizados.status = filtros.status;
    }
    if (filtros.profile !== undefined && filtros.profile !== '') {
        normalizados.profile = filtros.profile;
    }
    if (filtros.lastAccess !== undefined) {
        normalizados.lastAccess = filtros.lastAccess;
    }
    if (filtros.sort !== undefined && filtros.sort !== ORDEM_PADRAO) {
        normalizados.sort = filtros.sort;
    }
    if (filtros.page !== undefined && filtros.page !== PAGINA_PADRAO) {
        normalizados.page = filtros.page;
    }
    return normalizados;
}

const TODAS = ['foundation', 'accounts'] as const;

/**
 * Fábrica de chaves das contas, dono `foundation`: `todas` → `listas` → `lista(filtros)`
 * → `detalhes` → `detalhe(id)`. Nunca com a identidade do usuário (troca de conta limpa o cache).
 */
export const chavesContas = {
    todas: TODAS,
    listas: () => [...TODAS, 'lista'] as const,
    lista: (filtros: ParametrosListaContas) =>
        [...TODAS, 'lista', normalizarFiltrosLista(filtros)] as const,
    detalhes: () => [...TODAS, 'detalhe'] as const,
    detalhe: (id: string) => [...TODAS, 'detalhe', id] as const,
};

/** Uma página da lista; a anterior continua à vista enquanto a nova carrega. */
export function opcoesListaContas(cliente: ClienteApi, filtros: ParametrosListaContas) {
    const normalizados = normalizarFiltrosLista(filtros);
    return queryOptions({
        queryKey: chavesContas.lista(normalizados),
        queryFn: ({ signal }) => cliente.listarContas(normalizados, signal),
        placeholderData: keepPreviousData,
    });
}

/** Detalhe da conta, com `availableActions` (a interface não decide regra). */
export function opcoesConta(cliente: ClienteApi, id: string) {
    return queryOptions({
        queryKey: chavesContas.detalhe(id),
        queryFn: ({ signal }) => cliente.obterConta(id, signal),
    });
}

/**
 * Falha que deixa o detalhe em cache possivelmente desatualizado: 409 da conta (visão
 * desatualizada), 404 (a conta não existe mais) e indisponibilidade (resultado incerto
 * de gravação: reconciliar pela leitura).
 */
function exigeReleitura(erro: unknown): boolean {
    if (!(erro instanceof ErroApi)) {
        return false;
    }
    return (
        (erro.status === 409 && erro.categoria !== 'empresaIndisponivel') ||
        erro.status === 404 ||
        erro.categoria === 'indisponibilidade'
    );
}

/** Conta e comando de uma mutação. */
export interface VariaveisComandoConta {
    id: string;
    comando: ComandoConta;
}

/**
 * Correção e comandos sobre uma conta: o sucesso grava o detalhe devolvido e invalida só
 * as listas; 409/404/indisponibilidade invalidam o detalhe (404 também as listas). Sem otimista,
 * sem repetição.
 */
export function useComandoConta() {
    const cliente = useClienteApi();
    const clienteConsultas = useQueryClient();
    return useMutation<AccountDetail, unknown, VariaveisComandoConta>({
        mutationFn: ({ id, comando }) => cliente.comandarConta(id, comando),
        onSuccess: (detalhe, { id }) => {
            clienteConsultas.setQueryData(chavesContas.detalhe(id), detalhe);
            void clienteConsultas.invalidateQueries({ queryKey: chavesContas.listas() });
        },
        onError: (erro, { id }) => {
            if (exigeReleitura(erro)) {
                void clienteConsultas.invalidateQueries({ queryKey: chavesContas.detalhe(id) });
            }
            // A conta não existe mais: as listas que a mostram também estão desatualizadas.
            if (erro instanceof ErroApi && erro.status === 404) {
                void clienteConsultas.invalidateQueries({ queryKey: chavesContas.listas() });
            }
        },
    });
}

/** Criação de conta: grava o detalhe da conta nova e invalida só as listas. */
export function useCriarConta() {
    const cliente = useClienteApi();
    const clienteConsultas = useQueryClient();
    return useMutation<AccountDetail, unknown, CreateAccountRequest>({
        mutationFn: (requisicao) => cliente.criarConta(requisicao),
        onSuccess: (detalhe) => {
            clienteConsultas.setQueryData(chavesContas.detalhe(detalhe.id), detalhe);
            void clienteConsultas.invalidateQueries({ queryKey: chavesContas.listas() });
        },
    });
}

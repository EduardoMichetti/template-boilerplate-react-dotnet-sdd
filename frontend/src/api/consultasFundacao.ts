import { useMutation, useQuery } from '@tanstack/react-query';
import { useRef } from 'react';
import { useClienteApi } from './contextoClienteApi';
import type { CurrentUser, ThemePreference } from './tipos';

/** Chave da consulta de `/context`: começa pelo dono (`foundation`, ADR 0006 §1). */
export const CHAVE_CONTEXTO = ['foundation', 'context'] as const;

/**
 * `GET /api/v1/context` pela TanStack Query sobre o `ClienteApi`. 200 → `autenticado`, 403 →
 * `semPermissaoContexto`; 401 deixa a leitura pendente até a nova entrada.
 * `/tenant` e `/me` ficam no provedor de sessão.
 */
export function useContextoAcesso({ habilitada = true }: { habilitada?: boolean } = {}) {
    const cliente = useClienteApi();
    return useQuery({
        queryKey: CHAVE_CONTEXTO,
        queryFn: ({ signal }) => cliente.obterContexto(signal),
        enabled: habilitada,
    });
}

/** Permissões efetivas de `/context` (vazio enquanto carrega, em erro ou com 403: fail-closed). */
/** Permissões da fundação que abrem as telas de contas. */
export const PERMISSAO_LER_CONTAS = 'foundation.accounts.read';
export const PERMISSAO_GERIR_CONTAS = 'foundation.accounts.manage';

export function usePermissoesContexto({ habilitada = true }: { habilitada?: boolean } = {}) {
    const consulta = useContextoAcesso({ habilitada });
    return { consulta, permissoes: consulta.data?.permissions ?? [] };
}

/** Troca de tema pedida no seletor: o valor novo e o que estava aplicado antes. */
export interface TrocaTema {
    tema: ThemePreference;
    anterior: ThemePreference;
}

/**
 * `PUT /api/v1/me/theme` otimista: `aoAplicar` aplica o tema na hora; se a gravação falhar,
 * volta ao anterior, a menos que uma escolha mais nova já tenha vindo depois. Sem retentativa.
 */
export function useSalvarTema(aoAplicar: (tema: ThemePreference) => void) {
    const cliente = useClienteApi();
    const ultimaEscolha = useRef<ThemePreference | null>(null);
    return useMutation({
        mutationFn: ({ tema }: TrocaTema) => cliente.salvarTema(tema),
        onMutate: ({ tema }) => {
            ultimaEscolha.current = tema;
            aoAplicar(tema);
        },
        onError: (_erro, { tema, anterior }) => {
            if (ultimaEscolha.current === tema) {
                ultimaEscolha.current = anterior;
                aoAplicar(anterior);
            }
        },
    });
}

/** `PATCH /api/v1/me`: corrige o próprio nome; o sucesso devolve a conta atualizada. */
export function useAtualizarMinhaConta() {
    const cliente = useClienteApi();
    return useMutation<CurrentUser, unknown, string>({
        mutationFn: (nomeExibicao) => cliente.atualizarMinhaConta(nomeExibicao),
    });
}

import { queryOptions } from '@tanstack/react-query';
import type { ClienteApi } from './ClienteApi';

/** Chaves dos perfis, dono `foundation`. */
export const chavesPerfis = {
    todos: ['foundation', 'profiles'] as const,
};

/** Perfis do catálogo, com `assignable` calculado pelo servidor para a conta autenticada. */
export function opcoesPerfis(cliente: ClienteApi) {
    return queryOptions({
        queryKey: chavesPerfis.todos,
        queryFn: ({ signal }) => cliente.listarPerfis(signal),
    });
}

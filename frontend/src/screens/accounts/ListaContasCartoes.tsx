import type { ReactNode } from 'react';
import type { AccountSummary } from '../../api/tipos';
import { criadaEm, LinkConta, SelosItem, ultimoAcesso } from './ItensConta';

interface PropriedadesListaContas {
    contas: readonly AccountSummary[];
    /** Menu de ações de cada conta; `null` sem `foundation.accounts.manage`. */
    acoes: ((conta: AccountSummary) => ReactNode) | null;
}

/**
 * Variante estreita (< `lg`): `<ul>` de `<li>` com `<article>` titulado pelo nome; as
 * mesmas informações da tabela. Só apresentação.
 */
export function ListaContasCartoes({ contas, acoes }: PropriedadesListaContas) {
    return (
        <ul className="flex flex-col gap-3">
            {contas.map((conta) => (
                <li key={conta.id}>
                    <article
                        aria-labelledby={`conta-${conta.id}`}
                        className="flex flex-col gap-3 rounded-lg border border-borda bg-superficie p-4"
                    >
                        <div className="flex flex-wrap items-start justify-between gap-2">
                            <h3 id={`conta-${conta.id}`} className="min-w-0 font-semibold">
                                <LinkConta conta={conta} />
                            </h3>
                            {acoes?.(conta)}
                        </div>
                        <dl className="grid grid-cols-1 gap-x-4 gap-y-1 sm:grid-cols-[auto_1fr]">
                            <dt className="font-medium">E-mail</dt>
                            <dd className="break-all">{conta.email}</dd>
                            <dt className="font-medium">Perfil</dt>
                            <dd>{conta.profile.name}</dd>
                            <dt className="font-medium">Situação</dt>
                            <dd>
                                <SelosItem conta={conta} />
                            </dd>
                            <dt className="font-medium">Criada em</dt>
                            <dd>{criadaEm(conta)}</dd>
                            <dt className="font-medium">Último acesso</dt>
                            <dd>{ultimoAcesso(conta)}</dd>
                        </dl>
                    </article>
                </li>
            ))}
        </ul>
    );
}

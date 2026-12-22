import { Link } from 'react-router';
import {
    formatarData,
    rotuloSituacao,
    rotuloUltimoAcesso,
    selosConta,
} from '../../api/seletoresContas';
import type { AccountSummary } from '../../api/tipos';
import { SeloSituacao } from '../../components/ui/SeloSituacao';

/**
 * Peças comuns às duas variantes da lista: as mesmas informações na tabela e nos
 * cartões. Só apresentação.
 */

export function LinkConta({ conta }: { conta: AccountSummary }) {
    return (
        <Link to={`/contas/${conta.id}`} className="link break-words">
            {conta.displayName}
        </Link>
    );
}

/** Situação e selos (suporte, senha provisória), sempre com texto. */
export function SelosItem({ conta }: { conta: AccountSummary }) {
    const situacao = rotuloSituacao(conta);
    return (
        <span className="flex flex-wrap gap-1">
            <SeloSituacao tom={situacao.tom}>{situacao.texto}</SeloSituacao>
            {selosConta(conta).map((selo) => (
                <SeloSituacao key={selo.texto} tom={selo.tom}>
                    {selo.texto}
                </SeloSituacao>
            ))}
        </span>
    );
}

export function criadaEm(conta: AccountSummary): string {
    return formatarData(conta.createdAt);
}

export function ultimoAcesso(conta: AccountSummary): string {
    return rotuloUltimoAcesso(conta);
}

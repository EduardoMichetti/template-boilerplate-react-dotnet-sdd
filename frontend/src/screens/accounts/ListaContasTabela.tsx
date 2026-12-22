import type { ReactNode } from 'react';
import type { AccountSummary } from '../../api/tipos';
import { Tabela, type ColunaTabela } from '../../components/ui/Tabela';
import { criadaEm, LinkConta, SelosItem, ultimoAcesso } from './ItensConta';

interface PropriedadesListaContas {
    contas: readonly AccountSummary[];
    /** Menu de ações de cada conta; `null` sem `foundation.accounts.manage`. */
    acoes: ((conta: AccountSummary) => ReactNode) | null;
}

/**
 * Variante larga (≥ `lg`): tabela com legenda oculta, `<th scope="col">` e o nome como
 * cabeçalho da linha. Só apresentação.
 */
export function ListaContasTabela({ contas, acoes }: PropriedadesListaContas) {
    const colunas: ColunaTabela<AccountSummary>[] = [
        {
            id: 'nome',
            titulo: 'Nome',
            cabecalhoLinha: true,
            conteudo: (conta) => <LinkConta conta={conta} />,
        },
        {
            id: 'email',
            titulo: 'E-mail',
            conteudo: (conta) => <span className="break-all">{conta.email}</span>,
        },
        { id: 'perfil', titulo: 'Perfil', conteudo: (conta) => conta.profile.name },
        { id: 'situacao', titulo: 'Situação', conteudo: (conta) => <SelosItem conta={conta} /> },
        { id: 'criada', titulo: 'Criada em', conteudo: criadaEm },
        { id: 'acesso', titulo: 'Último acesso', conteudo: ultimoAcesso },
    ];
    if (acoes !== null) {
        colunas.push({ id: 'acoes', titulo: 'Ações', conteudo: acoes });
    }
    return (
        <Tabela
            legenda="Contas"
            legendaOculta
            colunas={colunas}
            linhas={contas}
            chaveLinha={(conta) => conta.id}
        />
    );
}

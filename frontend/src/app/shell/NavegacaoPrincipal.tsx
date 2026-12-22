import type { ReactNode } from 'react';
import { Link, NavLink } from 'react-router';
import {
    IconeContas,
    IconeExpandir,
    IconeMeuAcesso,
    IconeRecolher,
} from '../../components/icons/Icones';
import { Botao } from '../../components/ui/Botao';
import type { FaixaLargura } from '../../components/ui/useFaixaLargura';

interface PropriedadesNavegacao {
    id: string;
    faixa: FaixaLargura;
    /** Trilho (`md`–`lg`) expandido com rótulos. */
    trilhoExpandido: boolean;
    aoAlternarTrilho: () => void;
    /** Painel (< `md`) aberto. */
    painelAberto: boolean;
    nomeUsuario: string;
    /** Seletor "Tema", no topo do painel (< `md`). */
    seletorTema: ReactNode;
    /** Item escolhido (fecha o painel < `md`). */
    aoEscolher: () => void;
    /** Item "Contas", só com `foundation.accounts.read` em `/context`. */
    mostrarContas: boolean;
}

/**
 * Navegação principal: "Meu acesso" e, com
 * `foundation.accounts.read`, "Contas", com `aria-current="page"` pelo `NavLink`. ≥ `lg` coluna expandida; `md`–`lg` trilho com ícones e
 * "Expandir menu"/"Recolher menu"; < `md` painel abaixo do cabeçalho com o nome do usuário no
 * topo, aberto pelo botão "Menu". Estados só em memória; nenhum item de módulo.
 */
export function NavegacaoPrincipal(propriedades: PropriedadesNavegacao) {
    const {
        id,
        faixa,
        trilhoExpandido,
        aoAlternarTrilho,
        painelAberto,
        nomeUsuario,
        seletorTema,
        aoEscolher,
        mostrarContas,
    } = propriedades;
    const estreita = faixa === 'estreita';
    const comRotulo = faixa === 'larga' || estreita || trilhoExpandido;

    const largura = estreita
        ? 'w-full border-b'
        : comRotulo
          ? 'md:w-60 border-r'
          : 'md:w-16 border-r';

    return (
        <nav
            id={id}
            aria-label="Principal"
            hidden={estreita && !painelAberto}
            className={`${largura} border-borda bg-superficie-2 p-2`}
        >
            {estreita && (
                <p className="px-3 py-2 font-medium">
                    <Link to="/minha-conta" className="link" onClick={aoEscolher}>
                        {nomeUsuario}
                    </Link>
                </p>
            )}
            {estreita && <div className="mb-2 px-3">{seletorTema}</div>}
            {faixa === 'media' && (
                <Botao
                    variante="icone"
                    className="mb-2"
                    aria-expanded={trilhoExpandido}
                    aria-controls={id}
                    onClick={aoAlternarTrilho}
                >
                    {trilhoExpandido ? <IconeRecolher /> : <IconeExpandir />}
                    <span className={trilhoExpandido ? '' : 'sr-only'}>
                        {trilhoExpandido ? 'Recolher menu' : 'Expandir menu'}
                    </span>
                </Botao>
            )}
            <ul className="flex flex-col gap-1">
                <li>
                    <NavLink
                        to="/contexto"
                        className="link-navegacao min-h-11"
                        onClick={aoEscolher}
                    >
                        <IconeMeuAcesso />
                        <span className={comRotulo ? '' : 'sr-only'}>Meu acesso</span>
                    </NavLink>
                </li>
                {mostrarContas && (
                    <li>
                        <NavLink
                            to="/contas"
                            className="link-navegacao min-h-11"
                            onClick={aoEscolher}
                        >
                            <IconeContas />
                            <span className={comRotulo ? '' : 'sr-only'}>Contas</span>
                        </NavLink>
                    </li>
                )}
            </ul>
        </nav>
    );
}

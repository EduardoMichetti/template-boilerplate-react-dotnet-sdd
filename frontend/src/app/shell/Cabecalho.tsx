import type { ReactNode, Ref } from 'react';
import { Link } from 'react-router';
import { IndicadorCarregamento } from '../../components/IndicadorCarregamento';
import { IconeMenu } from '../../components/icons/Icones';
import { Botao } from '../../components/ui/Botao';

interface PropriedadesCabecalho {
    nomeEmpresa: string;
    /** Nome do usuário no cabeçalho (≥ `md`); abaixo de `md` vai ao topo do painel "Menu". */
    nomeUsuario: string | null;
    /** Seletor "Tema" (≥ `md`); nulo abaixo de `md` e sem navegação. */
    seletorTema: ReactNode;
    /** Botão "Menu" (< `md`); nulo quando não há navegação ou na faixa larga/média. */
    menu: { aberto: boolean; idPainel: string; aoAlternar: () => void } | null;
    /** Botão "Menu", que recebe o foco quando Esc fecha o painel. */
    refBotaoMenu: Ref<HTMLButtonElement>;
    saindo: boolean;
    aoSair: () => void;
}

/**
 * Cabeçalho da casca: empresa, usuário como link para "Minha conta",
 * seletor "Tema", botão "Menu" (< `md`) e "Sair".
 */
export function Cabecalho({
    nomeEmpresa,
    nomeUsuario,
    seletorTema,
    menu,
    refBotaoMenu,
    saindo,
    aoSair,
}: PropriedadesCabecalho) {
    return (
        <header className="flex items-center gap-3 border-b border-borda bg-superficie px-4 py-2">
            {menu !== null && (
                <Botao
                    ref={refBotaoMenu}
                    variante="icone"
                    className="min-h-11 min-w-11"
                    aria-expanded={menu.aberto}
                    aria-controls={menu.idPainel}
                    onClick={menu.aoAlternar}
                >
                    <IconeMenu />
                    <span>Menu</span>
                </Botao>
            )}
            <p className="min-w-0 flex-1 truncate font-semibold">{nomeEmpresa}</p>
            {nomeUsuario !== null && (
                <Link to="/minha-conta" className="link truncate">
                    {nomeUsuario}
                </Link>
            )}
            {seletorTema}
            {saindo && <IndicadorCarregamento rotulo="Saindo…" />}
            <Botao variante="secundaria" className="min-h-11" disabled={saindo} onClick={aoSair}>
                Sair
            </Botao>
        </header>
    );
}

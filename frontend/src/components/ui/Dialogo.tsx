import { useEffect, useId, useRef, type ReactNode } from 'react';
import { IconeFechar } from '../icons/Icones';

interface PropriedadesDialogoAberto {
    /** Título do passo à vista; nomeia o diálogo (`aria-labelledby`). */
    titulo: string;
    /** Envio em andamento: Esc e "Fechar" ficam bloqueados até terminar. */
    pendente?: boolean;
    aoFechar: () => void;
    children: ReactNode;
    /**
     * Para onde o foco vai ao fechar quando o elemento que abriu o diálogo não existe mais (ex.:
     * a linha foi remontada na troca de largura); lido no fechamento.
     */
    focoRetorno?: () => HTMLElement | null | undefined;
}

interface PropriedadesDialogo extends PropriedadesDialogoAberto {
    aberto: boolean;
}

/**
 * Diálogo modal do kit: `<dialog>` nativo aberto com `showModal` (fundo
 * inerte e Tab preso pelo navegador), título no cabeçalho com o botão "Fechar", corpo que rola por
 * dentro. Foco inicial em "Fechar"; Esc e "Fechar" chamam `aoFechar`; ao fechar, o foco volta a
 * quem abriu (ou a `focoRetorno`). Abaixo de `md` ocupa a tela inteira; a partir de `md` é um
 * cartão centralizado. Trocar o título (outro passo) não reabre nem move o foco. Fechado, não
 * fica montado. Só visual: o conteúdo e as regras são de quem usa.
 */
export function Dialogo({ aberto, ...propriedades }: PropriedadesDialogo) {
    return aberto ? <DialogoAberto {...propriedades} /> : null;
}

function DialogoAberto({
    titulo,
    pendente = false,
    aoFechar,
    children,
    focoRetorno,
}: PropriedadesDialogoAberto) {
    const dialogo = useRef<HTMLDialogElement>(null);
    const botaoFechar = useRef<HTMLButtonElement>(null);
    const idTitulo = useId();
    // Lido no fechamento: a tela pode trocar o destino enquanto o diálogo está aberto.
    const retorno = useRef(focoRetorno);
    useEffect(() => {
        retorno.current = focoRetorno;
    });

    useEffect(() => {
        const elemento = dialogo.current;
        const focoAnterior = document.activeElement;
        if (elemento !== null && !elemento.open) {
            elemento.showModal();
        }
        botaoFechar.current?.focus();
        return () => {
            if (elemento?.open === true) {
                elemento.close();
            }
            if (
                focoAnterior instanceof HTMLElement &&
                focoAnterior.isConnected &&
                focoAnterior !== document.body
            ) {
                focoAnterior.focus();
                return;
            }
            retorno.current?.()?.focus();
        };
    }, []);

    return (
        <dialog
            ref={dialogo}
            aria-labelledby={idTitulo}
            className="m-0 h-dvh max-h-none w-full max-w-none flex-col border-0 bg-superficie p-0 text-texto backdrop:bg-sobreposicao/70 open:flex md:m-auto md:h-fit md:max-h-[85dvh] md:max-w-md md:rounded-lg md:shadow-xl"
            onCancel={(evento) => {
                evento.preventDefault();
                if (!pendente) {
                    aoFechar();
                }
            }}
        >
            <div className="flex items-start justify-between gap-3 border-b border-borda px-4 py-3 md:px-6">
                <h2 id={idTitulo} className="min-w-0 pt-2 text-lg font-semibold break-words">
                    {titulo}
                </h2>
                <button
                    ref={botaoFechar}
                    type="button"
                    aria-label="Fechar"
                    disabled={pendente}
                    onClick={aoFechar}
                    className="botao-icone shrink-0 disabled:cursor-not-allowed disabled:text-desabilitado"
                >
                    <IconeFechar className="size-5" />
                </button>
            </div>
            <div className="min-h-0 flex-1 overflow-y-auto px-4 py-4 md:px-6">{children}</div>
        </dialog>
    );
}

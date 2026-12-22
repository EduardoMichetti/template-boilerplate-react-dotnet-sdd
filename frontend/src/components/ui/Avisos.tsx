import { Toast } from '@base-ui/react/toast';
import { useMemo, type ReactNode } from 'react';
import { IconeFechar } from '../icons/Icones';

/**
 * Região de avisos de sucesso: Toast do Base UI (sem `<style>` injetado), cada
 * aviso com `role="status"` e botão "Fechar aviso". O provedor fica no chunk das telas que o usam
 * (minha conta e troca de senha), fora do carregamento inicial. Falhas não passam por aqui: ficam
 * em `role="alert"` junto do formulário.
 */
export function ProvedorAvisos({ children }: { children: ReactNode }) {
    return (
        <Toast.Provider>
            {children}
            <Toast.Portal>
                <Toast.Viewport className="fixed right-4 bottom-4 z-50 flex w-80 max-w-[calc(100vw-2rem)] flex-col gap-2">
                    <ListaAvisos />
                </Toast.Viewport>
            </Toast.Portal>
        </Toast.Provider>
    );
}

function ListaAvisos() {
    const { toasts } = Toast.useToastManager();
    return toasts.map((aviso) => (
        <Toast.Root
            key={aviso.id}
            toast={aviso}
            role="status"
            className="flex items-start gap-3 rounded-lg border border-sucesso-borda bg-sucesso-fundo p-3 text-sucesso shadow-md"
        >
            <Toast.Description className="flex-1 pt-2" />
            <Toast.Close className="botao-icone text-sucesso" aria-label="Fechar aviso">
                <IconeFechar className="size-5" />
            </Toast.Close>
        </Toast.Root>
    ));
}

/** Mostra um aviso de sucesso na região de avisos. */
export function useAvisos(): { avisar: (texto: string) => void } {
    const gerenciador = Toast.useToastManager();
    return useMemo(
        () => ({
            avisar: (texto: string) => {
                gerenciador.add({ description: texto });
            },
        }),
        [gerenciador],
    );
}

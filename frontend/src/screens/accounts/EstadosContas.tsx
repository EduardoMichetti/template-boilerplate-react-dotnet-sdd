import { Link } from 'react-router';
import type { ErroApi } from '../../api/categoriasErro';
import { MensagemErro } from '../../components/MensagemErro';
import { TituloTela } from '../../components/TituloTela';
import { Botao } from '../../components/ui/Botao';
import { mensagemErroConta } from './mensagensErroConta';

/** "Sem permissão" no lugar da tela: `/context` sem a permissão ou 403 da API. */
export function SemPermissaoContas({ titulo, explicacao }: { titulo: string; explicacao: string }) {
    return (
        <section className="flex flex-col gap-4">
            <TituloTela>{titulo}</TituloTela>
            <div
                role="status"
                className="rounded border border-aviso-borda bg-aviso-fundo p-3 text-aviso"
            >
                <p className="font-semibold">Sem permissão</p>
                <p>{explicacao}</p>
            </div>
        </section>
    );
}

/** "Conta não encontrada" com o caminho de volta (id fora do formato ou 404). */
export function ContaNaoEncontrada() {
    return (
        <section className="flex flex-col gap-4">
            <TituloTela>Conta não encontrada</TituloTela>
            <p>A conta não existe nesta empresa ou o endereço está incompleto.</p>
            <p>
                <Link to="/contas" className="link">
                    Voltar para Contas
                </Link>
            </p>
        </section>
    );
}

/**
 * Erro de leitura com a mensagem da categoria, a referência copiável e "Tentar de novo" manual
 *.
 */
export function ErroLeitura({
    erro,
    aoTentarDeNovo,
}: {
    erro: ErroApi;
    aoTentarDeNovo: () => void;
}) {
    return (
        <div
            role="alert"
            className="rounded border border-perigo-borda bg-perigo-fundo p-3 text-perigo"
        >
            <MensagemErro erro={erro} />
            <Botao variante="secundaria" className="mt-2" onClick={aoTentarDeNovo}>
                Tentar de novo
            </Botao>
        </div>
    );
}

/**
 * Texto de uma falha de gravação: a mensagem do código ou a da categoria com a
 * referência e, na indisponibilidade, "Tentar de novo" (manual, mesma ação).
 */
export function TextoErroAcao({
    erro,
    aoTentarDeNovo,
}: {
    erro: ErroApi;
    aoTentarDeNovo?: (() => void) | undefined;
}) {
    const propria = mensagemErroConta(erro);
    if (propria !== null) {
        return <p>{propria.texto}</p>;
    }
    return (
        <>
            <MensagemErro erro={erro} />
            {erro.categoria === 'indisponibilidade' && aoTentarDeNovo !== undefined && (
                <Botao variante="secundaria" className="mt-2" onClick={aoTentarDeNovo}>
                    Tentar de novo
                </Botao>
            )}
        </>
    );
}

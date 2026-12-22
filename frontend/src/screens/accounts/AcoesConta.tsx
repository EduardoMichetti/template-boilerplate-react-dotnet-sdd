import { useEffect, useRef, useState } from 'react';
import type { ErroApi } from '../../api/categoriasErro';
import type { ComandoConta } from '../../api/ClienteApi';
import { useComandoConta } from '../../api/consultasContas';
import { rotuloAcao } from '../../api/seletoresContas';
import type { AccountAction, AccountDetail } from '../../api/tipos';
import { IndicadorCarregamento } from '../../components/IndicadorCarregamento';
import { useAvisos } from '../../components/ui/Avisos';
import { Botao } from '../../components/ui/Botao';
import { Dialogo } from '../../components/ui/Dialogo';
import { comoErroEnvio } from '../settings/errosFormulario';
import { ErroLeitura, TextoErroAcao } from './EstadosContas';
import { esperaLimite } from './mensagensErroConta';
import {
    PassoCorrecao,
    PassoEncerrarSessoes,
    PassoMotivo,
    PassoPerfil,
    PassoSenhaProvisoria,
    tituloPasso,
    type AcaoComPasso,
    type Executar,
    type PropriedadesPasso,
} from './PassosAcaoConta';

/** Aviso de sucesso de cada ação. */
const AVISOS: Readonly<Record<AccountAction, string>> = {
    correctData: 'Dados corrigidos.',
    changeProfile: 'Perfil trocado.',
    block: 'Conta bloqueada.',
    unblock: 'Conta desbloqueada.',
    deactivate: 'Conta desativada.',
    reactivate: 'Conta reativada.',
    resetPassword: 'Senha redefinida.',
    endSessions: 'Sessões encerradas.',
};

/** 409 de "a conta mudou": o diálogo volta ao passo 1 com o detalhe relido. */
const CONFLITOS_QUE_FICAM_NO_PASSO = new Set([
    'CONTA_ULTIMO_ADMINISTRADOR',
    'CONTA_EMAIL_JA_CADASTRADO',
]);

function contaMudou(erro: ErroApi): boolean {
    return (
        erro.status === 409 &&
        erro.categoria !== 'empresaIndisponivel' &&
        !CONFLITOS_QUE_FICAM_NO_PASSO.has(erro.codigo ?? '')
    );
}

/** Falha da última ação, com o comando para "Tentar de novo". */
interface Falha {
    erro: ErroApi;
    comando: ComandoConta;
}

/**
 * Envio dos comandos de uma conta: envio único, aviso de sucesso, erro no alerta do diálogo e
 * espera do 429 (ações bloqueadas até o prazo, sem reenvio).
 */
function useExecucao(
    id: string,
    aoConcluir: () => void,
    aoFalhar: (falha: Falha | null) => void,
): { executar: Executar; pendente: boolean; bloqueado: boolean } {
    const mutacao = useComandoConta();
    const { avisar } = useAvisos();
    const [bloqueado, definirBloqueado] = useState(false);
    const temporizador = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

    useEffect(
        () => () => {
            clearTimeout(temporizador.current);
        },
        [],
    );

    const executar: Executar = async (comando, doCampo) => {
        aoFalhar(null);
        try {
            await mutacao.mutateAsync({ id, comando });
        } catch (erro) {
            const erroApi = comoErroEnvio(erro);
            if (doCampo?.(erroApi) !== true) {
                aoFalhar({ erro: erroApi, comando });
            }
            const espera = esperaLimite(erroApi);
            if (espera !== null) {
                definirBloqueado(true);
                clearTimeout(temporizador.current);
                temporizador.current = setTimeout(() => {
                    definirBloqueado(false);
                }, espera);
            }
            return erroApi;
        }
        avisar(AVISOS[comando.acao]);
        aoConcluir();
        return null;
    };

    return { executar, pendente: mutacao.isPending, bloqueado };
}

/** Leitura do detalhe que alimenta o diálogo (a tela é a dona da consulta). */
export interface LeituraConta {
    conta: AccountDetail | undefined;
    erro: ErroApi | null;
    tentarDeNovo: () => void;
}

interface PropriedadesDialogoAcoesConta {
    id: string;
    /** Nome mostrado no título enquanto o detalhe não chega. */
    nome: string;
    leitura: LeituraConta;
    /** Fecha o diálogo; `concluida` quando uma ação foi aplicada. */
    aoFechar: (concluida: boolean) => void;
    /** Destino do foco quando o botão "Ações" que abriu não existe mais. */
    focoRetorno: () => HTMLElement | null | undefined;
}

/**
 * Diálogo de ações da conta: passo 1 com as `availableActions` (a interface não
 * decide regra), passo da ação com formulário e consequência, aviso e fechamento no sucesso, sem
 * trocar de tela. Erros de §3.4 no alerta do diálogo; 409 "a conta mudou" volta ao passo 1.
 */
export function DialogoAcoesConta({
    id,
    nome,
    leitura,
    aoFechar,
    focoRetorno,
}: PropriedadesDialogoAcoesConta) {
    const [acao, definirAcao] = useState<AcaoComPasso | null>(null);
    const [falha, definirFalha] = useState<Falha | null>(null);
    // Ação cujo botão recebe o foco quando o passo 1 volta (por "Voltar" ou por conflito).
    const [focoAcao, definirFocoAcao] = useState<AccountAction | null>(null);
    const execucao = useExecucao(
        id,
        () => {
            aoFechar(true);
        },
        (nova) => {
            definirFalha(nova);
            if (nova !== null && contaMudou(nova.erro)) {
                definirFocoAcao(nova.comando.acao);
                definirAcao(null);
            }
        },
    );
    const conta = leitura.conta;
    const nomeAtual = conta?.displayName ?? nome;
    const disponiveis = conta?.availableActions ?? [];
    const passo = acao !== null && disponiveis.includes(acao) ? acao : null;
    const desabilitado = execucao.pendente || execucao.bloqueado;

    const voltar = (): void => {
        definirFalha(null);
        definirFocoAcao(acao);
        definirAcao(null);
    };
    const escolher = (escolhida: AccountAction): void => {
        definirFalha(null);
        if (escolhida === 'unblock') {
            void execucao.executar({ acao: 'unblock' });
            return;
        }
        definirAcao(escolhida);
    };

    let corpo;
    if (conta === undefined) {
        corpo =
            leitura.erro === null ? (
                <IndicadorCarregamento rotulo="Carregando ações…" />
            ) : (
                <ErroLeitura erro={leitura.erro} aoTentarDeNovo={leitura.tentarDeNovo} />
            );
    } else if (passo === null) {
        corpo = (
            <PassoEscolha
                acoes={disponiveis}
                focoAcao={focoAcao}
                desabilitado={desabilitado}
                aoEscolher={escolher}
            />
        );
    } else {
        const propriedades: PropriedadesPasso = {
            conta,
            executar: execucao.executar,
            desabilitado,
            aoVoltar: voltar,
        };
        corpo = <CorpoPasso acao={passo} propriedades={propriedades} />;
    }

    return (
        <Dialogo
            aberto
            titulo={
                passo === null ? `Ações da conta de ${nomeAtual}` : tituloPasso(passo, nomeAtual)
            }
            pendente={execucao.pendente}
            aoFechar={() => {
                aoFechar(false);
            }}
            focoRetorno={focoRetorno}
        >
            <div className="flex flex-col gap-4">
                <div
                    role="alert"
                    className="rounded border border-perigo-borda bg-perigo-fundo p-3 text-perigo empty:hidden"
                >
                    {falha !== null && (
                        <TextoErroAcao
                            erro={falha.erro}
                            aoTentarDeNovo={() => {
                                void execucao.executar(falha.comando);
                            }}
                        />
                    )}
                </div>
                {execucao.pendente && <IndicadorCarregamento rotulo="Enviando…" />}
                {corpo}
            </div>
        </Dialogo>
    );
}

function CorpoPasso({
    acao,
    propriedades,
}: {
    acao: AcaoComPasso;
    propriedades: PropriedadesPasso;
}) {
    switch (acao) {
        case 'correctData':
            return <PassoCorrecao {...propriedades} />;
        case 'changeProfile':
            return <PassoPerfil {...propriedades} />;
        case 'block':
        case 'deactivate':
            return <PassoMotivo key={acao} acao={acao} {...propriedades} />;
        case 'reactivate':
        case 'resetPassword':
            return <PassoSenhaProvisoria key={acao} acao={acao} {...propriedades} />;
        case 'endSessions':
            return <PassoEncerrarSessoes {...propriedades} />;
    }
}

/**
 * Passo 1: um botão por ação, na ordem do servidor. Ao voltar a ele, o foco vai à ação de onde
 * se voltou; sem ela (o detalhe relido não a oferece mais), ao "Fechar" do diálogo.
 */
function PassoEscolha({
    acoes,
    focoAcao,
    desabilitado,
    aoEscolher,
}: {
    acoes: readonly AccountAction[];
    focoAcao: AccountAction | null;
    desabilitado: boolean;
    aoEscolher: (acao: AccountAction) => void;
}) {
    const lista = useRef<HTMLUListElement>(null);
    useEffect(() => {
        if (focoAcao === null) {
            return;
        }
        const botao = lista.current?.querySelector<HTMLElement>(`[data-acao="${focoAcao}"]`);
        const fechar = lista.current
            ?.closest('dialog')
            ?.querySelector<HTMLElement>('button[aria-label="Fechar"]');
        (botao ?? fechar)?.focus();
    }, [focoAcao]);

    if (acoes.length === 0) {
        return <p>Nenhuma ação disponível para esta conta.</p>;
    }
    return (
        <ul ref={lista} aria-label="Ações disponíveis" className="flex flex-col gap-2">
            {acoes.map((acao) => (
                <li key={acao}>
                    <Botao
                        variante="secundaria"
                        data-acao={acao}
                        disabled={desabilitado}
                        className="w-full justify-start"
                        onClick={() => {
                            aoEscolher(acao);
                        }}
                    >
                        {rotuloAcao(acao)}
                    </Botao>
                </li>
            ))}
        </ul>
    );
}

/**
 * Botão "Ações" de uma conta (lista e detalhe): abre o diálogo de ações. O atributo `data-acoes-conta`
 * deixa a tela reencontrá-lo para devolver o foco depois de uma troca de largura.
 */
export function BotaoAcoesConta({
    id,
    nome,
    aoAbrir,
}: {
    id: string;
    nome: string;
    aoAbrir: () => void;
}) {
    return (
        <Botao
            variante="secundaria"
            aria-label={`Ações da conta de ${nome}`}
            aria-haspopup="dialog"
            data-acoes-conta={id}
            onClick={aoAbrir}
        >
            Ações
        </Botao>
    );
}

/** Botão "Ações" da conta na página, ou o título da tela quando ele não existe mais. */
export function focoDepoisDasAcoes(id: string): HTMLElement | null {
    return (
        document.querySelector<HTMLElement>(`[data-acoes-conta="${id}"]`) ??
        document.querySelector<HTMLElement>('main [data-titulo-tela]')
    );
}

/**
 * Ações do detalhe: botão "Ações" quando o servidor oferece alguma e o diálogo com o
 * detalhe já carregado.
 */
export function AcoesConta({ conta }: { conta: AccountDetail }) {
    const [aberto, definirAberto] = useState(false);
    return (
        <>
            {conta.availableActions.length > 0 && (
                <div>
                    <BotaoAcoesConta
                        id={conta.id}
                        nome={conta.displayName}
                        aoAbrir={() => {
                            definirAberto(true);
                        }}
                    />
                </div>
            )}
            {aberto && (
                <DialogoAcoesConta
                    id={conta.id}
                    nome={conta.displayName}
                    leitura={{ conta, erro: null, tentarDeNovo: () => undefined }}
                    aoFechar={() => {
                        definirAberto(false);
                    }}
                    focoRetorno={() => focoDepoisDasAcoes(conta.id)}
                />
            )}
        </>
    );
}

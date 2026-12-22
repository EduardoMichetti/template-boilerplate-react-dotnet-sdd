import { useQuery } from '@tanstack/react-query';
import { useEffect, useEffectEvent, useMemo, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { ErroApi } from '../../api/categoriasErro';
import { opcoesConta, opcoesListaContas } from '../../api/consultasContas';
import { opcoesPerfis } from '../../api/consultasPerfis';
import { useClienteApi } from '../../api/contextoClienteApi';
import type { AccountSummary } from '../../api/tipos';
import { IndicadorCarregamento } from '../../components/IndicadorCarregamento';
import { TituloTela } from '../../components/TituloTela';
import { Botao } from '../../components/ui/Botao';
import { EstadoVazio } from '../../components/ui/EstadoVazio';
import { Paginacao } from '../../components/ui/Paginacao';
import { useFaixaLargura } from '../../components/ui/useFaixaLargura';
import { useSessao } from '../../session/ProvedorSessao';
import { BotaoAcoesConta, DialogoAcoesConta, focoDepoisDasAcoes } from './AcoesConta';
import { BarraFiltrosContas } from './BarraFiltrosContas';
import { ErroLeitura, SemPermissaoContas } from './EstadosContas';
import {
    comFiltros,
    comPagina,
    escreverFiltros,
    FILTROS_PADRAO,
    lerFiltros,
    paraFiltrosApi,
    temFiltro,
    type FiltrosContas,
} from './filtrosContas';
import { ListaContasCartoes } from './ListaContasCartoes';
import { ListaContasTabela } from './ListaContasTabela';
import { usePermissoesContas } from './permissoesContas';

/** Pausa na digitação antes da busca automática. */
const ESPERA_BUSCA_MS = 400;

const SEM_PERMISSAO = 'Sua conta não tem permissão para ver as contas da empresa.';

function comoErroApi(erro: unknown): ErroApi {
    return erro instanceof ErroApi ? erro : new ErroApi({ categoria: 'erroInesperado' });
}

function totalContas(total: number): string {
    return total === 1 ? '1 conta' : `${String(total)} contas`;
}

/**
 * Lista de contas (`/contas`). Casca fina: lê os filtros do endereço,
 * busca pela Query, trata os estados e escolhe a variante pela largura (tabela ≥ `lg`,
 * cartões abaixo), com busca digitada, filtros, página e diálogo de ações acima das variantes.
 * As ações do diálogo vêm do detalhe (`availableActions`), lido só quando ele abre; são feitas ali
 * mesmo, sem sair da lista.
 */
export function TelaListaContas() {
    const cliente = useClienteApi();
    const { estado } = useSessao();
    const idPropria = 'usuario' in estado ? estado.usuario.id : null;
    const faixa = useFaixaLargura();
    const permissoes = usePermissoesContas();
    const [parametros, definirParametros] = useSearchParams();
    const filtros = useMemo(() => lerFiltros(parametros), [parametros]);

    const lista = useQuery({
        ...opcoesListaContas(cliente, paraFiltrosApi(filtros)),
        enabled: permissoes.ler,
    });
    const perfis = useQuery({ ...opcoesPerfis(cliente), enabled: permissoes.ler });

    // Texto digitado: acompanha a busca do endereço quando ela muda por fora (voltar, limpar),
    // sem reescrever o que a pessoa ainda digita (o endereço guarda o texto aparado).
    const [textoBusca, definirTextoBusca] = useState(filtros.busca);
    const [buscaAplicada, definirBuscaAplicada] = useState(filtros.busca);
    if (buscaAplicada !== filtros.busca) {
        definirBuscaAplicada(filtros.busca);
        if (textoBusca.trim() !== filtros.busca) {
            definirTextoBusca(filtros.busca);
        }
    }

    const [contaDialogo, definirContaDialogo] = useState<{ id: string; nome: string } | null>(null);
    const detalheDialogo = useQuery({
        ...opcoesConta(cliente, contaDialogo?.id ?? ''),
        enabled: contaDialogo !== null && permissoes.gerir,
    });

    // Depois de uma ação, a lista é relida: se a conta saiu dela (filtro), o botão que tinha o
    // foco sumiu e o foco vai ao título da tela.
    // Guarda o instante da leitura à vista quando a ação terminou; vale a primeira leitura depois.
    const focoAposReleitura = useRef<number | null>(null);
    useEffect(() => {
        const desde = focoAposReleitura.current;
        if (desde === null || lista.dataUpdatedAt <= desde) {
            return;
        }
        focoAposReleitura.current = null;
        if (document.activeElement === document.body) {
            document.querySelector<HTMLElement>('main [data-titulo-tela]')?.focus();
        }
    }, [lista.dataUpdatedAt]);

    const aplicar = (novos: FiltrosContas, substituir = false): void => {
        definirParametros(escreverFiltros(novos), { replace: substituir });
    };

    // Busca ao digitar: 400 ms depois da última tecla, a partir de 1
    // caractere; texto vazio (apagar ou o × do campo) busca na hora. Substitui a entrada do
    // histórico, para o "Voltar" não passar por cada tecla. Enter e "Buscar" aplicam na hora.
    const buscarTexto = useEffectEvent((busca: string) => {
        aplicar(comFiltros(filtros, { busca }), true);
    });
    useEffect(() => {
        const busca = textoBusca.trim();
        if (busca === filtros.busca) {
            return;
        }
        const buscar = (): void => {
            buscarTexto(busca);
        };
        if (busca === '') {
            buscar();
            return;
        }
        const temporizador = setTimeout(buscar, ESPERA_BUSCA_MS);
        return () => {
            clearTimeout(temporizador);
        };
    }, [textoBusca, filtros.busca]);

    if (permissoes.carregando) {
        return (
            <section className="flex flex-col gap-4">
                <TituloTela>Contas</TituloTela>
                <IndicadorCarregamento />
            </section>
        );
    }
    if (permissoes.erro !== null) {
        return (
            <section className="flex flex-col gap-4">
                <TituloTela>Contas</TituloTela>
                <ErroLeitura erro={permissoes.erro} aoTentarDeNovo={permissoes.tentarDeNovo} />
            </section>
        );
    }
    const erroLista = lista.isError ? comoErroApi(lista.error) : null;
    if (!permissoes.ler || erroLista?.categoria === 'semPermissao') {
        return <SemPermissaoContas titulo="Contas" explicacao={SEM_PERMISSAO} />;
    }

    const acoes = permissoes.gerir
        ? (conta: AccountSummary) =>
              conta.id === idPropria ? null : (
                  <BotaoAcoesConta
                      id={conta.id}
                      nome={conta.displayName}
                      aoAbrir={() => {
                          definirContaDialogo({ id: conta.id, nome: conta.displayName });
                      }}
                  />
              )
        : null;

    const pagina = lista.data;
    const vazia = pagina?.items.length === 0;

    let resultados;
    if (lista.isPending) {
        resultados = <IndicadorCarregamento />;
    } else if (erroLista !== null && pagina === undefined) {
        resultados = <ErroLeitura erro={erroLista} aoTentarDeNovo={() => void lista.refetch()} />;
    } else if (pagina !== undefined && vazia && pagina.totalItems === 0) {
        resultados = (
            <EstadoVazio
                titulo="Nenhuma conta encontrada"
                acao={
                    <Botao
                        variante="secundaria"
                        onClick={() => {
                            aplicar(FILTROS_PADRAO);
                        }}
                    >
                        Limpar filtros
                    </Botao>
                }
            >
                Ajuste a busca ou os filtros.
            </EstadoVazio>
        );
    } else if (pagina !== undefined && vazia) {
        resultados = (
            <EstadoVazio
                titulo="Esta página não existe"
                acao={
                    <Botao
                        variante="secundaria"
                        onClick={() => {
                            aplicar(comPagina(filtros, FILTROS_PADRAO.pagina));
                        }}
                    >
                        Ir para a primeira página
                    </Botao>
                }
            >
                {`A lista tem ${String(pagina.totalPages)} página(s).`}
            </EstadoVazio>
        );
    } else if (pagina !== undefined) {
        resultados = (
            <>
                {erroLista !== null && (
                    <ErroLeitura erro={erroLista} aoTentarDeNovo={() => void lista.refetch()} />
                )}
                <p role="status" className="text-texto-suave">
                    {totalContas(pagina.totalItems)}
                </p>
                {faixa === 'larga' ? (
                    <div className="overflow-x-auto">
                        <ListaContasTabela contas={pagina.items} acoes={acoes} />
                    </div>
                ) : (
                    <ListaContasCartoes contas={pagina.items} acoes={acoes} />
                )}
                <Paginacao
                    pagina={filtros.pagina}
                    totalPaginas={Math.max(1, pagina.totalPages)}
                    aoMudar={(numero) => {
                        aplicar(comPagina(filtros, numero));
                    }}
                />
            </>
        );
    }

    return (
        <section className="flex flex-col gap-4">
            <div className="flex flex-wrap items-center justify-between gap-3">
                <TituloTela>Contas</TituloTela>
                {permissoes.gerir && (
                    <Link to="/contas/nova" className="botao-primario">
                        Nova conta
                    </Link>
                )}
            </div>
            <BarraFiltrosContas
                filtros={filtros}
                textoBusca={textoBusca}
                aoMudarTextoBusca={definirTextoBusca}
                aoBuscar={() => {
                    aplicar(comFiltros(filtros, { busca: textoBusca.trim() }));
                }}
                aoMudarFiltros={(mudanca) => {
                    aplicar(comFiltros(filtros, mudanca));
                }}
                perfis={perfis.data?.items ?? []}
                mostrarLimpar={temFiltro(filtros) && !vazia}
                aoLimpar={() => {
                    aplicar(FILTROS_PADRAO);
                }}
            />
            <section
                aria-label="Contas encontradas"
                aria-busy={lista.isPlaceholderData}
                className={`flex flex-col gap-3 transition-opacity ${lista.isPlaceholderData ? 'opacity-60' : ''}`}
            >
                {resultados}
            </section>
            {contaDialogo !== null && (
                <DialogoAcoesConta
                    key={contaDialogo.id}
                    id={contaDialogo.id}
                    nome={contaDialogo.nome}
                    leitura={{
                        conta: detalheDialogo.data,
                        erro: detalheDialogo.isError ? comoErroApi(detalheDialogo.error) : null,
                        tentarDeNovo: () => void detalheDialogo.refetch(),
                    }}
                    aoFechar={(concluida) => {
                        focoAposReleitura.current = concluida ? lista.dataUpdatedAt : null;
                        definirContaDialogo(null);
                    }}
                    focoRetorno={() => focoDepoisDasAcoes(contaDialogo.id)}
                />
            )}
        </section>
    );
}

import type { Profile } from '../../api/tipos';
import { Botao } from '../../components/ui/Botao';
import { Campo } from '../../components/ui/Campo';
import { Selecao, type OpcaoSelecao } from '../../components/ui/Selecao';
import {
    ACESSOS_FILTRO,
    ORDENS_FILTRO,
    perfilNoFormato,
    SITUACOES_FILTRO,
    TAMANHO_MAXIMO_BUSCA,
    valorPermitido,
    type FiltrosContas,
} from './filtrosContas';

type MudancaFiltros = Partial<Omit<FiltrosContas, 'pagina'>>;

interface PropriedadesBarraFiltros {
    filtros: FiltrosContas;
    /** Texto digitado e ainda não enviado (estado da tela, acima das variantes). */
    textoBusca: string;
    aoMudarTextoBusca: (texto: string) => void;
    aoBuscar: () => void;
    aoMudarFiltros: (mudanca: MudancaFiltros) => void;
    perfis: readonly Profile[];
    /** "Limpar filtros" na barra (fora do estado vazio, que tem o próprio). */
    mostrarLimpar: boolean;
    aoLimpar: () => void;
}

const OPCOES_SITUACAO: readonly OpcaoSelecao[] = [
    { valor: '', rotulo: 'Todas' },
    { valor: 'ativa', rotulo: 'Ativa' },
    { valor: 'bloqueada', rotulo: 'Bloqueada' },
    { valor: 'desativada', rotulo: 'Desativada' },
];

const OPCOES_ACESSO: readonly OpcaoSelecao[] = [
    { valor: '', rotulo: 'Qualquer' },
    { valor: 'nunca', rotulo: 'Nunca entrou' },
    { valor: '30', rotulo: 'Mais de 30 dias' },
    { valor: '90', rotulo: 'Mais de 90 dias' },
];

const OPCOES_ORDEM: readonly OpcaoSelecao[] = [
    { valor: 'nome', rotulo: 'Nome' },
    { valor: 'acesso', rotulo: 'Último acesso' },
];

/**
 * Busca e filtros da lista: busca enviada com Enter ou "Buscar"; selects nativos
 * aplicados na hora. Só apresentação: o endereço é escrito pela tela.
 */
export function BarraFiltrosContas({
    filtros,
    textoBusca,
    aoMudarTextoBusca,
    aoBuscar,
    aoMudarFiltros,
    perfis,
    mostrarLimpar,
    aoLimpar,
}: PropriedadesBarraFiltros) {
    const opcoesPerfil: OpcaoSelecao[] = [
        { valor: '', rotulo: 'Todos' },
        ...perfis.map((perfil) => ({ valor: perfil.code, rotulo: perfil.name })),
    ];
    if (filtros.perfil !== null && !perfis.some((perfil) => perfil.code === filtros.perfil)) {
        opcoesPerfil.push({ valor: filtros.perfil, rotulo: filtros.perfil });
    }

    return (
        <div className="flex flex-col gap-3 rounded-lg border border-borda bg-superficie p-4">
            <form
                role="search"
                aria-label="Buscar contas"
                className="flex flex-wrap items-end gap-2"
                onSubmit={(evento) => {
                    evento.preventDefault();
                    aoBuscar();
                }}
            >
                <div className="min-w-0 flex-1 basis-56">
                    <Campo
                        id="contas-busca"
                        rotulo="Buscar por nome ou e-mail"
                        type="search"
                        maxLength={TAMANHO_MAXIMO_BUSCA}
                        value={textoBusca}
                        onChange={(evento) => {
                            aoMudarTextoBusca(evento.target.value);
                        }}
                    />
                </div>
                <Botao type="submit" variante="secundaria">
                    Buscar
                </Botao>
            </form>
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 xl:grid-cols-4">
                <Selecao
                    id="contas-situacao"
                    rotulo="Situação"
                    opcoes={OPCOES_SITUACAO}
                    value={filtros.situacao ?? ''}
                    onChange={(evento) => {
                        aoMudarFiltros({
                            situacao: valorPermitido(evento.target.value, SITUACOES_FILTRO),
                        });
                    }}
                />
                <Selecao
                    id="contas-perfil"
                    rotulo="Perfil"
                    opcoes={opcoesPerfil}
                    value={filtros.perfil ?? ''}
                    onChange={(evento) => {
                        aoMudarFiltros({ perfil: perfilNoFormato(evento.target.value) });
                    }}
                />
                <Selecao
                    id="contas-acesso"
                    rotulo="Último acesso"
                    opcoes={OPCOES_ACESSO}
                    value={filtros.acesso ?? ''}
                    onChange={(evento) => {
                        aoMudarFiltros({
                            acesso: valorPermitido(evento.target.value, ACESSOS_FILTRO),
                        });
                    }}
                />
                <Selecao
                    id="contas-ordem"
                    rotulo="Ordem"
                    opcoes={OPCOES_ORDEM}
                    value={filtros.ordem}
                    onChange={(evento) => {
                        aoMudarFiltros({
                            ordem: valorPermitido(evento.target.value, ORDENS_FILTRO) ?? 'nome',
                        });
                    }}
                />
            </div>
            {mostrarLimpar && (
                <div>
                    <Botao variante="clara" onClick={aoLimpar}>
                        Limpar filtros
                    </Botao>
                </div>
            )}
        </div>
    );
}

import { useQuery } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { Link, useParams } from 'react-router';
import { ErroApi } from '../../api/categoriasErro';
import { opcoesConta } from '../../api/consultasContas';
import { useClienteApi } from '../../api/contextoClienteApi';
import {
    formatarData,
    formatarDataHora,
    rotuloMotivo,
    rotuloSituacao,
    rotuloUltimoAcesso,
    selosConta,
} from '../../api/seletoresContas';
import type { AccountDetail } from '../../api/tipos';
import { IndicadorCarregamento } from '../../components/IndicadorCarregamento';
import { TituloTela } from '../../components/TituloTela';
import { Cartao } from '../../components/ui/Cartao';
import { SeloSituacao } from '../../components/ui/SeloSituacao';
import { useSessao } from '../../session/ProvedorSessao';
import { AcoesConta } from './AcoesConta';
import { ContaNaoEncontrada, ErroLeitura, SemPermissaoContas } from './EstadosContas';
import { usePermissoesContas } from './permissoesContas';

/** Id de conta: UUID (v7 no servidor); fora do formato, nem consulta a API. */
const FORMATO_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function bloqueioAdministrativo(conta: AccountDetail): string {
    if (!conta.administrativeBlock) {
        return 'Não';
    }
    return conta.blockReason === undefined
        ? 'Sim — definido pelo procedimento restrito'
        : `Sim — ${rotuloMotivo(conta.blockReason)}`;
}

function desativacao(conta: AccountDetail): string {
    if (conta.status !== 'deactivated') {
        return 'Não';
    }
    return conta.deactivationReason === undefined
        ? 'Definida pelo procedimento restrito'
        : rotuloMotivo(conta.deactivationReason);
}

function senhaProvisoria(conta: AccountDetail): string {
    const prazo =
        conta.provisionalPasswordExpiresAt === undefined
            ? ''
            : formatarDataHora(conta.provisionalPasswordExpiresAt);
    switch (conta.passwordStatus) {
        case 'definitive':
            return 'Não';
        case 'provisional':
            return prazo === '' ? 'Pendente' : `Pendente, vale até ${prazo}`;
        case 'provisionalExpired':
            return prazo === '' ? 'Vencida' : `Vencida em ${prazo}`;
    }
}

/** Dados da conta: tudo do item mais o que só o detalhe traz. */
function DadosConta({ conta }: { conta: AccountDetail }) {
    const situacao = rotuloSituacao(conta);
    const linhas: [string, ReactNode][] = [
        ['E-mail', <span className="break-all">{conta.email}</span>],
        ['Perfil', conta.profile.name],
        ['Situação', <SeloSituacao tom={situacao.tom}>{situacao.texto}</SeloSituacao>],
        ['Bloqueio administrativo', bloqueioAdministrativo(conta)],
        ['Desativação', desativacao(conta)],
        ['Senha provisória', senhaProvisoria(conta)],
        ['Primeiro acesso', conta.firstAccessCompleted ? 'Concluído' : 'Ainda não fez'],
        ['Criada em', formatarData(conta.createdAt)],
        ['Último acesso', rotuloUltimoAcesso(conta)],
        [
            'Última alteração',
            conta.updatedAt === undefined ? 'Sem registro' : formatarDataHora(conta.updatedAt),
        ],
    ];
    return (
        <Cartao titulo="Dados da conta">
            <dl className="grid grid-cols-1 gap-x-6 gap-y-2 sm:grid-cols-[auto_1fr]">
                {linhas.map(([termo, valor]) => (
                    <div key={termo} className="contents">
                        <dt className="font-medium">{termo}</dt>
                        <dd>{valor}</dd>
                    </div>
                ))}
            </dl>
        </Cartao>
    );
}

function ConteudoDetalhe({ conta }: { conta: AccountDetail }) {
    const { estado } = useSessao();
    const propria = 'usuario' in estado && estado.usuario.id === conta.id;
    return (
        <section className="flex flex-col gap-4">
            <div className="flex flex-col gap-2">
                <TituloTela>{conta.displayName}</TituloTela>
                <div className="flex flex-wrap gap-1">
                    {selosConta(conta).map((selo) => (
                        <SeloSituacao key={selo.texto} tom={selo.tom}>
                            {selo.texto}
                        </SeloSituacao>
                    ))}
                </div>
            </div>
            {propria ? (
                <p>
                    Para alterar a sua conta, use{' '}
                    <Link to="/minha-conta" className="link">
                        Minha conta
                    </Link>
                    .
                </p>
            ) : (
                <AcoesConta conta={conta} />
            )}
            <DadosConta conta={conta} />
            <p>
                <Link to="/contas" className="link">
                    Voltar para Contas
                </Link>
            </p>
        </section>
    );
}

/**
 * Detalhe da conta (`/contas/:id`): dados, selos e as ações que o servidor oferece
 * (`availableActions`). A própria conta não tem ações. Id fora do formato ou 404 → "Conta não
 * encontrada"; 403 → "Sem permissão"; outra falha → mensagem e "Tentar de novo".
 */
export function TelaDetalheConta() {
    const cliente = useClienteApi();
    const { id = '' } = useParams();
    const permissoes = usePermissoesContas();
    const idValido = FORMATO_ID.test(id);
    const consulta = useQuery({ ...opcoesConta(cliente, id), enabled: idValido && permissoes.ler });

    if (!idValido) {
        return <ContaNaoEncontrada />;
    }
    if (permissoes.carregando) {
        return <IndicadorCarregamento />;
    }
    if (permissoes.erro !== null) {
        return <ErroLeitura erro={permissoes.erro} aoTentarDeNovo={permissoes.tentarDeNovo} />;
    }
    if (!permissoes.ler) {
        return (
            <SemPermissaoContas
                titulo="Conta"
                explicacao="Sua conta não tem permissão para ver as contas da empresa."
            />
        );
    }
    const erro = consulta.error instanceof ErroApi ? consulta.error : null;
    if (erro?.status === 404) {
        return <ContaNaoEncontrada />;
    }
    if (erro?.categoria === 'semPermissao') {
        return (
            <SemPermissaoContas
                titulo="Conta"
                explicacao="Sua conta não tem permissão para ver as contas da empresa."
            />
        );
    }
    if (consulta.data !== undefined) {
        return <ConteudoDetalhe key={consulta.data.id} conta={consulta.data} />;
    }
    if (consulta.isError) {
        return (
            <ErroLeitura
                erro={erro ?? new ErroApi({ categoria: 'erroInesperado' })}
                aoTentarDeNovo={() => void consulta.refetch()}
            />
        );
    }
    return <IndicadorCarregamento />;
}

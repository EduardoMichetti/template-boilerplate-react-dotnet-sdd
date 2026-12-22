import { ErroApi } from '../../api/categoriasErro';
import {
    PERMISSAO_GERIR_CONTAS,
    PERMISSAO_LER_CONTAS,
    usePermissoesContexto,
} from '../../api/consultasFundacao';

export interface PermissoesContas {
    /** `/context` ainda não respondeu. */
    carregando: boolean;
    /** Falha de `/context` que não é falta de permissão (403): a tela mostra e oferece repetir. */
    erro: ErroApi | null;
    tentarDeNovo: () => void;
    ler: boolean;
    gerir: boolean;
}

/**
 * O que a conta pode fazer nas telas de contas, só pelas permissões de `/context`: o
 * servidor continua a barreira (403 da API leva ao mesmo estado). Sem dado, nada é permitido.
 */
export function usePermissoesContas(): PermissoesContas {
    const { consulta, permissoes } = usePermissoesContexto();
    const erro =
        consulta.error instanceof ErroApi && consulta.error.categoria !== 'semPermissao'
            ? consulta.error
            : consulta.isError && !(consulta.error instanceof ErroApi)
              ? new ErroApi({ categoria: 'erroInesperado' })
              : null;
    return {
        carregando: consulta.isPending && consulta.fetchStatus !== 'idle',
        erro,
        tentarDeNovo: () => {
            void consulta.refetch();
        },
        ler: permissoes.includes(PERMISSAO_LER_CONTAS),
        gerir: permissoes.includes(PERMISSAO_GERIR_CONTAS),
    };
}

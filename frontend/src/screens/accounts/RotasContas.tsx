import { Route, Routes } from 'react-router';
import { ProvedorAvisos } from '../../components/ui/Avisos';
import { PaginaNaoEncontrada } from '../PaginaNaoEncontrada';
import { TelaCriarConta } from './TelaCriarConta';
import { TelaDetalheConta } from './TelaDetalheConta';
import { TelaListaContas } from './TelaListaContas';

/**
 * Rotas de `/contas/*`, num único chunk sob demanda: TanStack Form, Zod e Base
 * UI fora do carregamento inicial. A região de avisos fica acima das três telas, para o aviso
 * "Conta criada." sobreviver à navegação até o detalhe.
 */
export function RotasContas() {
    return (
        <ProvedorAvisos>
            <Routes>
                <Route index element={<TelaListaContas />} />
                <Route path="nova" element={<TelaCriarConta />} />
                <Route path=":id" element={<TelaDetalheConta />} />
                <Route path="*" element={<PaginaNaoEncontrada comSessao />} />
            </Routes>
        </ProvedorAvisos>
    );
}

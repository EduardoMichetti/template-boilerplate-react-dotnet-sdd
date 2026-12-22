import { lazy, Suspense, type ReactNode } from 'react';
import { Navigate, Route, Routes, useLocation } from 'react-router';
import { AreaProtegida } from '../components/AreaProtegida';
import { AvisoNovaVersao } from '../components/AvisoNovaVersao';
import { DialogoNovaEntrada } from '../components/DialogoNovaEntrada';
import { IndicadorCarregamento } from '../components/IndicadorCarregamento';
import { PaginaNaoEncontrada } from '../screens/PaginaNaoEncontrada';
import { TelaContexto } from '../screens/TelaContexto';
import { TelaEmpresaIndisponivel } from '../screens/TelaEmpresaIndisponivel';
import { TelaEntrada } from '../screens/TelaEntrada';
import { TelaIndisponivel } from '../screens/TelaIndisponivel';
import { useSessao } from '../session/ProvedorSessao';
import { LayoutSimples } from './LayoutSimples';
import { LayoutPrincipal } from './shell/LayoutPrincipal';

const recarregarPagina = (): void => {
    window.location.reload();
};

// Telas de "settings" sob demanda: TanStack Form, Zod e Base UI ficam fora do chunk inicial.
const TelaMinhaConta = lazy(() =>
    import('../screens/settings/TelaMinhaConta').then((m) => ({ default: m.TelaMinhaConta })),
);
const TelaTrocarMinhaSenha = lazy(() =>
    import('../screens/settings/TelaTrocarMinhaSenha').then((m) => ({
        default: m.TelaTrocarMinhaSenha,
    })),
);
// Telas de contas (lista, criação, detalhe) num chunk só, sob demanda.
const RotasContas = lazy(() =>
    import('../screens/accounts/RotasContas').then((m) => ({ default: m.RotasContas })),
);
const TelaTrocaSenhaObrigatoria = lazy(() =>
    import('../screens/settings/TelaTrocaSenhaObrigatoria').then((m) => ({
        default: m.TelaTrocaSenhaObrigatoria,
    })),
);

/** Tela carregada sob demanda, com o indicador de carregamento no lugar dela. */
function SobDemanda({ children }: { children: ReactNode }) {
    return <Suspense fallback={<IndicadorCarregamento />}>{children}</Suspense>;
}

/** Rotas de quem não tem sessão: `/entrar`; `/` e `/contexto` levam a `/entrar` (sem retorno). */
function RotasAnonimas() {
    const { pathname } = useLocation();
    return (
        <LayoutSimples chave={pathname === '/entrar' ? 'entrada' : `fora:${pathname}`}>
            <Routes>
                <Route path="/entrar" element={<TelaEntrada />} />
                <Route path="/" element={<Navigate to="/entrar" replace />} />
                <Route path="/contexto" element={<Navigate to="/entrar" replace />} />
                <Route path="/trocar-senha" element={<Navigate to="/entrar" replace />} />
                <Route path="*" element={<PaginaNaoEncontrada comSessao={false} />} />
            </Routes>
        </LayoutSimples>
    );
}

/** Rotas autenticadas, dentro da casca (rota de layout `LayoutPrincipal`). */
function RotasAutenticadas() {
    return (
        <Routes>
            <Route path="/" element={<Navigate to="/contexto" replace />} />
            <Route path="/entrar" element={<Navigate to="/contexto" replace />} />
            <Route path="/trocar-senha" element={<Navigate to="/contexto" replace />} />
            <Route element={<LayoutPrincipal />}>
                <Route path="/contexto" element={<TelaContexto />} />
                <Route
                    path="/minha-conta"
                    element={
                        <SobDemanda>
                            <TelaMinhaConta />
                        </SobDemanda>
                    }
                />
                <Route
                    path="/minha-conta/senha"
                    element={
                        <SobDemanda>
                            <TelaTrocarMinhaSenha />
                        </SobDemanda>
                    }
                />
                <Route
                    path="/contas/*"
                    element={
                        <SobDemanda>
                            <RotasContas />
                        </SobDemanda>
                    }
                />
                <Route path="*" element={<PaginaNaoEncontrada comSessao />} />
            </Route>
        </Routes>
    );
}

/** Troca obrigatória da senha provisória: só `/trocar-senha`, fora da casca. */
function RotasTrocaSenha() {
    return (
        <LayoutSimples chave="trocaSenha">
            <Routes>
                <Route
                    path="/trocar-senha"
                    element={
                        <SobDemanda>
                            <TelaTrocaSenhaObrigatoria />
                        </SobDemanda>
                    }
                />
                <Route path="*" element={<Navigate to="/trocar-senha" replace />} />
            </Routes>
        </LayoutSimples>
    );
}

/**
 * Roteamento declarativo por estado da sessão (ADR 0007 §3): estados fora da casca
 * em `LayoutSimples`; estados autenticados dentro da casca, envolvida inteira pela
 * `AreaProtegida` (escondida e inerte durante a nova entrada, remontada a cada descarte).
 */
export function Roteador() {
    const sessao = useSessao();
    const { estado } = sessao;

    let conteudo;
    switch (estado.tipo) {
        case 'carregando':
            conteudo = (
                <LayoutSimples chave="carregando">
                    <IndicadorCarregamento />
                </LayoutSimples>
            );
            break;
        case 'indisponivel':
            conteudo = (
                <LayoutSimples chave="indisponivel">
                    <TelaIndisponivel
                        traceId={estado.traceId}
                        recarregar={estado.recarregar}
                        aoTentarNovamente={sessao.tentarNovamente}
                        aoRecarregar={recarregarPagina}
                    />
                </LayoutSimples>
            );
            break;
        case 'anonimo':
            conteudo = <RotasAnonimas />;
            break;
        case 'trocaSenhaObrigatoria':
            conteudo = <RotasTrocaSenha />;
            break;
        case 'empresaIndisponivel':
            conteudo = (
                <LayoutPrincipal semNavegacao>
                    <TelaEmpresaIndisponivel />
                </LayoutPrincipal>
            );
            break;
        case 'autenticado':
        case 'reautenticando':
            conteudo = (
                <>
                    <AreaProtegida
                        key={sessao.geracao}
                        escondida={estado.tipo === 'reautenticando'}
                    >
                        <RotasAutenticadas />
                    </AreaProtegida>
                    {estado.tipo === 'reautenticando' && (
                        <DialogoNovaEntrada
                            nomeEmpresa={estado.tenant.displayName}
                            aoEntrar={sessao.entrarNovamente}
                            aoSair={sessao.sairDoDialogo}
                        />
                    )}
                </>
            );
            break;
    }

    return (
        <>
            {conteudo}
            {sessao.novaVersao && <AvisoNovaVersao aoRecarregar={recarregarPagina} />}
        </>
    );
}

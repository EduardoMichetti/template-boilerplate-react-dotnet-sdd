import { useState } from 'react';
import type { ErroApi } from '../../api/categoriasErro';
import { IndicadorCarregamento } from '../../components/IndicadorCarregamento';
import { MensagemErro } from '../../components/MensagemErro';
import { TituloTela } from '../../components/TituloTela';
import { Botao } from '../../components/ui/Botao';
import { useSessao } from '../../session/ProvedorSessao';
import { FormularioTrocaSenha } from './FormularioTrocaSenha';

/**
 * Troca obrigatória da senha provisória (`/trocar-senha`), fora da casca: só o
 * nome da empresa e da conta, o formulário e "Sair". Com a provisória vencida, só a orientação
 * de pedir nova senha ao administrador e "Sair". O sucesso leva a "Meu acesso" sem nova entrada.
 */
export function TelaTrocaSenhaObrigatoria() {
    const sessao = useSessao();
    const { estado } = sessao;
    const [saindo, definirSaindo] = useState(false);
    const [erroSaida, definirErroSaida] = useState<ErroApi | null>(null);

    if (estado.tipo !== 'trocaSenhaObrigatoria') {
        return null;
    }
    const vencida = estado.usuario.passwordStatus === 'provisionalExpired';

    const sair = async (): Promise<void> => {
        definirSaindo(true);
        definirErroSaida(null);
        const erro = await sessao.sair();
        definirSaindo(false);
        definirErroSaida(erro);
    };

    const botaoSair = (
        <Botao variante="secundaria" disabled={saindo} onClick={() => void sair()}>
            Sair
        </Botao>
    );

    return (
        <section className="mx-auto flex w-full max-w-md flex-col gap-4">
            <TituloTela>{vencida ? 'Senha provisória vencida' : 'Troque sua senha'}</TituloTela>
            <div>
                <p className="text-lg text-texto-suave">{estado.tenant.displayName}</p>
                <p>{estado.usuario.displayName}</p>
            </div>
            {vencida ? (
                <>
                    <p className="rounded border border-aviso-borda bg-aviso-fundo p-3 text-aviso">
                        Sua senha provisória venceu. Peça uma nova senha ao administrador da
                        empresa.
                    </p>
                    <div>{botaoSair}</div>
                </>
            ) : (
                <>
                    <p>
                        Para continuar, defina uma senha nova. A senha provisória vale só para este
                        primeiro acesso.
                    </p>
                    <FormularioTrocaSenha
                        idBase="troca-obrigatoria"
                        aoEnviar={sessao.trocarSenha}
                        acoes={botaoSair}
                    />
                </>
            )}
            {saindo && <IndicadorCarregamento rotulo="Saindo…" />}
            {erroSaida !== null && (
                <div role="alert" className="text-perigo-texto">
                    <MensagemErro erro={erroSaida} />
                </div>
            )}
        </section>
    );
}

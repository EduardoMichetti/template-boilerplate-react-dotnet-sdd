import { Link } from 'react-router';
import { TituloTela } from '../../components/TituloTela';
import { ProvedorAvisos, useAvisos } from '../../components/ui/Avisos';
import { Cartao } from '../../components/ui/Cartao';
import { useSessao } from '../../session/ProvedorSessao';
import { FormularioTrocaSenha } from './FormularioTrocaSenha';

/** Aviso do sucesso voluntário. */
export const AVISO_SENHA_TROCADA = 'Senha trocada. As outras sessões foram encerradas.';

function ConteudoTrocarMinhaSenha() {
    const sessao = useSessao();
    const { avisar } = useAvisos();
    return (
        <section className="flex max-w-xl flex-col gap-4">
            <TituloTela>Trocar minha senha</TituloTela>
            <Cartao>
                <FormularioTrocaSenha
                    idBase="minha-senha"
                    aoEnviar={sessao.trocarSenha}
                    aoConcluir={() => {
                        avisar(AVISO_SENHA_TROCADA);
                    }}
                />
            </Cartao>
            <p>
                <Link to="/minha-conta" className="link">
                    Voltar para Minha conta
                </Link>
            </p>
        </section>
    );
}

/**
 * Troca voluntária da própria senha (`/minha-conta/senha`): a sessão desta aba
 * continua (cookie novo na resposta) e as outras sessões da conta são encerradas.
 */
export function TelaTrocarMinhaSenha() {
    return (
        <ProvedorAvisos>
            <ConteudoTrocarMinhaSenha />
        </ProvedorAvisos>
    );
}

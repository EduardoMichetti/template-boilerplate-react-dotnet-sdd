import { useForm } from '@tanstack/react-form';
import { useState } from 'react';
import { Link } from 'react-router';
import * as z from 'zod';
import type { ErroApi } from '../../api/categoriasErro';
import { useAtualizarMinhaConta } from '../../api/consultasFundacao';
import type { CurrentUser } from '../../api/tipos';
import { IndicadorCarregamento } from '../../components/IndicadorCarregamento';
import { MensagemErro } from '../../components/MensagemErro';
import { TituloTela } from '../../components/TituloTela';
import { ProvedorAvisos, useAvisos } from '../../components/ui/Avisos';
import { Botao } from '../../components/ui/Botao';
import { Campo } from '../../components/ui/Campo';
import { Cartao } from '../../components/ui/Cartao';
import { useSessao } from '../../session/ProvedorSessao';
import {
    comoErroEnvio,
    errosDeCampo,
    LIMPAR_ERRO_SERVIDOR,
    mensagemCampo,
} from './errosFormulario';

const TAMANHO_MAXIMO_NOME = 120;
const MENSAGEM_NOME = `O nome de exibição deve ter de 1 a ${String(TAMANHO_MAXIMO_NOME)} caracteres.`;

/** Mesma regra de `RegrasFormatoConta.NomeExibicao` no servidor: 1 a 120 depois de aparar. */
const esquema = z.object({
    nome: z.string().trim().min(1, MENSAGEM_NOME).max(TAMANHO_MAXIMO_NOME, MENSAGEM_NOME),
});

/** Aviso do nome salvo. */
export const AVISO_NOME_SALVO = 'Nome salvo.';

const MENSAGENS_CONFLITO: Readonly<Record<string, string>> = {
    CONTA_ALTERACAO_CONCORRENTE: 'A conta foi alterada por outra operação. Tente de novo.',
};

function FormularioNome({ usuario }: { usuario: CurrentUser }) {
    const sessao = useSessao();
    const { avisar } = useAvisos();
    const atualizar = useAtualizarMinhaConta();
    const [erroGeral, definirErroGeral] = useState<ErroApi | null>(null);

    const formulario = useForm({
        defaultValues: { nome: usuario.displayName },
        validators: { onSubmit: esquema },
        onSubmit: async ({ value, formApi }) => {
            definirErroGeral(null);
            let atualizado: CurrentUser;
            try {
                atualizado = await atualizar.mutateAsync(value.nome.trim());
            } catch (erro) {
                const erroApi = comoErroEnvio(erro);
                if (erroApi.categoria === 'entradaInvalida') {
                    const { campos, restante } = errosDeCampo(erroApi, { displayName: 'nome' });
                    if (campos.nome !== undefined) {
                        const mensagem = campos.nome;
                        formApi.setFieldMeta('nome', (meta) => ({
                            ...meta,
                            errorMap: { ...meta.errorMap, onServer: mensagem },
                        }));
                    }
                    if (restante) {
                        definirErroGeral(erroApi);
                    }
                    return;
                }
                definirErroGeral(erroApi);
                return;
            }
            sessao.atualizarUsuario(atualizado);
            formApi.reset({ nome: atualizado.displayName });
            avisar(AVISO_NOME_SALVO);
        },
    });

    const conflito =
        erroGeral?.codigo === undefined ? undefined : MENSAGENS_CONFLITO[erroGeral.codigo];

    return (
        <form
            noValidate
            className="flex flex-col gap-4"
            onSubmit={(evento) => {
                evento.preventDefault();
                void formulario.handleSubmit();
            }}
        >
            <formulario.Field name="nome" validators={LIMPAR_ERRO_SERVIDOR}>
                {(campo) => (
                    <Campo
                        id="minha-conta-nome"
                        rotulo="Nome"
                        name={campo.name}
                        autoComplete="name"
                        value={campo.state.value}
                        onBlur={campo.handleBlur}
                        onChange={(evento) => {
                            campo.handleChange(evento.target.value);
                        }}
                        erro={mensagemCampo(campo.state.meta.errors)}
                    />
                )}
            </formulario.Field>
            <div role="alert" className="text-perigo-texto empty:hidden">
                {erroGeral !== null &&
                    (conflito === undefined ? (
                        <MensagemErro erro={erroGeral} />
                    ) : (
                        <p>{conflito}</p>
                    ))}
            </div>
            <formulario.Subscribe selector={(estado) => estado.isSubmitting}>
                {(enviando) => (
                    <>
                        {enviando && <IndicadorCarregamento rotulo="Salvando…" />}
                        <div>
                            <Botao type="submit" disabled={enviando}>
                                Salvar
                            </Botao>
                        </div>
                    </>
                )}
            </formulario.Subscribe>
        </form>
    );
}

function ConteudoMinhaConta() {
    const { estado } = useSessao();
    if (estado.tipo !== 'autenticado') {
        return null;
    }
    const { usuario } = estado;
    return (
        <section className="flex max-w-xl flex-col gap-4">
            <TituloTela>Minha conta</TituloTela>
            <Cartao titulo="Dados da conta">
                <div className="flex flex-col gap-4">
                    <FormularioNome usuario={usuario} />
                    <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-2">
                        <dt className="font-medium">E-mail</dt>
                        <dd className="break-all">{usuario.email}</dd>
                        <dt className="font-medium">Perfil</dt>
                        <dd>{usuario.profile.name}</dd>
                    </dl>
                </div>
            </Cartao>
            <Cartao titulo="Senha">
                <Link to="/minha-conta/senha" className="link">
                    Trocar minha senha
                </Link>
            </Cartao>
        </section>
    );
}

/**
 * Minha conta (`/minha-conta`): nome editável com "Salvar" (o cabeçalho
 * acompanha), e-mail e perfil como texto, link para trocar a senha. O tema fica no seletor da
 * barra do usuário.
 */
export function TelaMinhaConta() {
    return (
        <ProvedorAvisos>
            <ConteudoMinhaConta />
        </ProvedorAvisos>
    );
}

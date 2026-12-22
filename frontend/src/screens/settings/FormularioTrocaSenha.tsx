import { useForm } from '@tanstack/react-form';
import { useEffect, useRef, useState, type ReactNode } from 'react';
import * as z from 'zod';
import type { ErroApi } from '../../api/categoriasErro';
import { IndicadorCarregamento } from '../../components/IndicadorCarregamento';
import { MensagemErro } from '../../components/MensagemErro';
import { Botao } from '../../components/ui/Botao';
import { Campo } from '../../components/ui/Campo';
import { errosDeCampo, LIMPAR_ERRO_SERVIDOR, mensagemCampo } from './errosFormulario';
import { esquemaPoliticaSenha, REGRAS_SENHA, TAMANHO_MAXIMO_SENHA } from './politicaSenha';

/** Mesmas regras e mensagens de `ValidadorRequisicaoTrocarPropriaSenha` no servidor. */
const esquema = z
    .object({
        senhaAtual: z
            .string()
            .min(1, 'Informe a senha atual.')
            .max(
                TAMANHO_MAXIMO_SENHA,
                `A senha atual deve ter de 1 a ${String(TAMANHO_MAXIMO_SENHA)} caracteres.`,
            ),
        novaSenha: esquemaPoliticaSenha('A nova senha'),
        confirmacao: z.string(),
    })
    .refine((valor) => valor.confirmacao === valor.novaSenha, {
        path: ['confirmacao'],
        error: 'A confirmação precisa ser igual à nova senha.',
        when: () => true,
    });

type CampoSenha = 'senhaAtual' | 'novaSenha' | 'confirmacao';

const CAMPOS_CONTRATO: Readonly<Record<string, CampoSenha>> = {
    currentPassword: 'senhaAtual',
    newPassword: 'novaSenha',
};

/** Códigos 422 que pertencem a um campo. */
const ERROS_REGRA: Readonly<Record<string, { campo: CampoSenha; mensagem: string }>> = {
    CONTA_SENHA_ATUAL_INCORRETA: { campo: 'senhaAtual', mensagem: 'Senha atual incorreta.' },
    CONTA_SENHA_IGUAL_ATUAL: {
        campo: 'novaSenha',
        mensagem: 'A nova senha precisa ser diferente da atual.',
    },
};

const VALORES_VAZIOS = { senhaAtual: '', novaSenha: '', confirmacao: '' };

interface PropriedadesFormularioTrocaSenha {
    /** Prefixo dos ids dos campos. */
    idBase: string;
    /** Envia a troca; nulo = concluída. */
    aoEnviar: (senhaAtual: string, novaSenha: string) => Promise<ErroApi | null>;
    /** Chamado depois do sucesso, com o formulário já limpo. */
    aoConcluir?: () => void;
    /** Ações ao lado de "Trocar senha" (ex.: "Sair" na troca obrigatória). */
    acoes?: ReactNode;
}

/**
 * Senha atual, nova e confirmação: regras visíveis antes do
 * envio, validação igual à do servidor, erros do servidor no campo certo (`errorMap.onServer`,
 * limpo quando o campo muda), campos de senha limpos depois de qualquer falha e 429 bloqueando o
 * envio até o prazo de `Retry-After`, sem reenviar.
 */
export function FormularioTrocaSenha({
    idBase,
    aoEnviar,
    aoConcluir,
    acoes,
}: PropriedadesFormularioTrocaSenha) {
    const [erroGeral, definirErroGeral] = useState<ErroApi | null>(null);
    const [bloqueado, definirBloqueado] = useState(false);
    const temporizadorBloqueio = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

    useEffect(
        () => () => {
            clearTimeout(temporizadorBloqueio.current);
        },
        [],
    );

    const formulario = useForm({
        defaultValues: VALORES_VAZIOS,
        validators: { onSubmit: esquema },
        onSubmit: async ({ value, formApi }) => {
            definirErroGeral(null);
            const erro = await aoEnviar(value.senhaAtual, value.novaSenha);
            if (erro === null) {
                formApi.reset(VALORES_VAZIOS);
                aoConcluir?.();
                return;
            }
            for (const campo of ['senhaAtual', 'novaSenha', 'confirmacao'] as const) {
                formApi.setFieldValue(campo, '', { dontValidate: true, dontUpdateMeta: true });
            }
            const doCampo = (campo: CampoSenha, mensagem: string): void => {
                formApi.setFieldMeta(campo, (meta) => ({
                    ...meta,
                    errorMap: { ...meta.errorMap, onServer: mensagem },
                }));
            };
            const regra = erro.codigo === undefined ? undefined : ERROS_REGRA[erro.codigo];
            if (regra !== undefined) {
                doCampo(regra.campo, regra.mensagem);
                return;
            }
            if (erro.categoria === 'entradaInvalida') {
                const { campos, restante } = errosDeCampo(erro, CAMPOS_CONTRATO);
                for (const [campo, mensagem] of Object.entries(campos)) {
                    doCampo(campo as CampoSenha, mensagem);
                }
                if (restante) {
                    definirErroGeral(erro);
                }
                return;
            }
            definirErroGeral(erro);
            if (erro.categoria === 'muitasTentativas') {
                definirBloqueado(true);
                temporizadorBloqueio.current = setTimeout(
                    () => {
                        definirBloqueado(false);
                    },
                    (erro.retryAfterSegundos ?? 60) * 1000,
                );
            }
        },
    });

    return (
        <form
            noValidate
            className="flex flex-col gap-4"
            onSubmit={(evento) => {
                evento.preventDefault();
                if (!bloqueado) {
                    void formulario.handleSubmit();
                }
            }}
        >
            <formulario.Field name="senhaAtual" validators={LIMPAR_ERRO_SERVIDOR}>
                {(campo) => (
                    <Campo
                        id={`${idBase}-senha-atual`}
                        rotulo="Senha atual"
                        name={campo.name}
                        type="password"
                        autoComplete="current-password"
                        value={campo.state.value}
                        onBlur={campo.handleBlur}
                        onChange={(evento) => {
                            campo.handleChange(evento.target.value);
                        }}
                        erro={mensagemCampo(campo.state.meta.errors)}
                    />
                )}
            </formulario.Field>
            <formulario.Field name="novaSenha" validators={LIMPAR_ERRO_SERVIDOR}>
                {(campo) => (
                    <Campo
                        id={`${idBase}-nova-senha`}
                        rotulo="Nova senha"
                        name={campo.name}
                        type="password"
                        autoComplete="new-password"
                        ajuda={REGRAS_SENHA}
                        value={campo.state.value}
                        onBlur={campo.handleBlur}
                        onChange={(evento) => {
                            campo.handleChange(evento.target.value);
                        }}
                        erro={mensagemCampo(campo.state.meta.errors)}
                    />
                )}
            </formulario.Field>
            <formulario.Field name="confirmacao" validators={LIMPAR_ERRO_SERVIDOR}>
                {(campo) => (
                    <Campo
                        id={`${idBase}-confirmacao`}
                        rotulo="Confirme a nova senha"
                        name={campo.name}
                        type="password"
                        autoComplete="new-password"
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
                {erroGeral !== null && <MensagemErro erro={erroGeral} />}
            </div>
            <formulario.Subscribe selector={(estado) => estado.isSubmitting}>
                {(enviando) => (
                    <>
                        {enviando && <IndicadorCarregamento rotulo="Trocando a senha…" />}
                        <div className="flex flex-wrap gap-3">
                            <Botao type="submit" disabled={enviando || bloqueado}>
                                Trocar senha
                            </Botao>
                            {acoes}
                        </div>
                    </>
                )}
            </formulario.Subscribe>
        </form>
    );
}

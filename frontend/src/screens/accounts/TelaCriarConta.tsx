import { useForm } from '@tanstack/react-form';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router';
import * as z from 'zod';
import type { ErroApi } from '../../api/categoriasErro';
import { useCriarConta } from '../../api/consultasContas';
import { opcoesPerfis } from '../../api/consultasPerfis';
import { useClienteApi } from '../../api/contextoClienteApi';
import type { AccountDetail } from '../../api/tipos';
import { IndicadorCarregamento } from '../../components/IndicadorCarregamento';
import { TituloTela } from '../../components/TituloTela';
import { useAvisos } from '../../components/ui/Avisos';
import { Botao } from '../../components/ui/Botao';
import { Campo } from '../../components/ui/Campo';
import { Cartao } from '../../components/ui/Cartao';
import { Selecao } from '../../components/ui/Selecao';
import {
    comoErroEnvio,
    errosDeCampo,
    LIMPAR_ERRO_SERVIDOR,
    mensagemCampo,
} from '../settings/errosFormulario';
import { REGRAS_SENHA } from '../settings/politicaSenha';
import { ErroLeitura, SemPermissaoContas, TextoErroAcao } from './EstadosContas';
import {
    esquemaEmail,
    esquemaNome,
    esquemaSenhaConfirmada,
    MENSAGEM_PERFIL,
} from './esquemasConta';
import {
    CAMPOS_CONTRATO_CONTA,
    esperaLimite,
    mensagemErroConta,
    type CampoConta,
} from './mensagensErroConta';
import { usePermissoesContas } from './permissoesContas';

/** Aviso da criação. */
export const AVISO_CONTA_CRIADA = 'Conta criada.';

const AVISO_PROVISORIA =
    'A pessoa vai trocar esta senha no primeiro acesso; ela vale por 7 dias. Entregue-a por um canal seguro.';

const esquema = z
    .object({
        nome: esquemaNome,
        email: esquemaEmail,
        perfil: z.string().min(1, MENSAGEM_PERFIL),
    })
    .and(esquemaSenhaConfirmada('A senha', 'A confirmação precisa ser igual à senha.'));

const VALORES_INICIAIS = { nome: '', email: '', perfil: '', senha: '', confirmacao: '' };

type CampoFormulario = keyof typeof VALORES_INICIAIS;

/** Campos do formulário que recebem erro do servidor, a partir dos campos do contrato. */
const CAMPOS_FORMULARIO: Readonly<Partial<Record<CampoConta, CampoFormulario>>> = {
    nome: 'nome',
    email: 'email',
    perfil: 'perfil',
    senha: 'senha',
};

function FormularioCriacao() {
    const cliente = useClienteApi();
    const navegar = useNavigate();
    const { avisar } = useAvisos();
    const criar = useCriarConta();
    const perfis = useQuery(opcoesPerfis(cliente));
    const [erroGeral, definirErroGeral] = useState<ErroApi | null>(null);
    const [bloqueado, definirBloqueado] = useState(false);
    const [tentativas, definirTentativas] = useState(0);
    const temporizador = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
    const refFormulario = useRef<HTMLFormElement>(null);

    useEffect(
        () => () => {
            clearTimeout(temporizador.current);
        },
        [],
    );

    // Foco no primeiro campo com erro depois de cada envio recusado.
    useEffect(() => {
        if (tentativas > 0) {
            refFormulario.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus();
        }
    }, [tentativas]);

    const formulario = useForm({
        defaultValues: VALORES_INICIAIS,
        validators: { onSubmit: esquema },
        onSubmitInvalid: () => {
            definirTentativas((total) => total + 1);
        },
        onSubmit: async ({ value, formApi }) => {
            definirErroGeral(null);
            let criada: AccountDetail;
            try {
                criada = await criar.mutateAsync({
                    displayName: value.nome.trim(),
                    email: value.email.trim(),
                    profile: value.perfil,
                    password: value.senha,
                });
            } catch (erro) {
                const erroApi = comoErroEnvio(erro);
                for (const campo of ['senha', 'confirmacao'] as const) {
                    formApi.setFieldValue(campo, '', { dontValidate: true, dontUpdateMeta: true });
                }
                const noCampo = (campo: CampoFormulario, mensagem: string): void => {
                    formApi.setFieldMeta(campo, (meta) => ({
                        ...meta,
                        errorMap: { ...meta.errorMap, onServer: mensagem },
                    }));
                };
                const propria = mensagemErroConta(erroApi);
                const campoProprio =
                    propria?.campo === undefined ? undefined : CAMPOS_FORMULARIO[propria.campo];
                if (propria !== null && campoProprio !== undefined) {
                    noCampo(campoProprio, propria.texto);
                } else if (erroApi.categoria === 'entradaInvalida') {
                    const { campos, restante } = errosDeCampo(erroApi, CAMPOS_CONTRATO_CONTA);
                    for (const [campo, mensagem] of Object.entries(campos)) {
                        const doFormulario = CAMPOS_FORMULARIO[campo as CampoConta];
                        if (doFormulario !== undefined) {
                            noCampo(doFormulario, mensagem);
                        }
                    }
                    if (restante) {
                        definirErroGeral(erroApi);
                    }
                } else {
                    definirErroGeral(erroApi);
                    const espera = esperaLimite(erroApi);
                    if (espera !== null) {
                        definirBloqueado(true);
                        temporizador.current = setTimeout(() => {
                            definirBloqueado(false);
                        }, espera);
                    }
                }
                definirTentativas((total) => total + 1);
                return;
            }
            avisar(AVISO_CONTA_CRIADA);
            void navegar(`/contas/${criada.id}`);
        },
    });

    const opcoesPerfil = [
        { valor: '', rotulo: 'Selecione um perfil' },
        ...(perfis.data?.items ?? [])
            .filter((perfil) => perfil.assignable)
            .map((perfil) => ({ valor: perfil.code, rotulo: perfil.name })),
    ];

    return (
        <form
            ref={refFormulario}
            noValidate
            className="flex flex-col gap-4"
            onSubmit={(evento) => {
                evento.preventDefault();
                if (!bloqueado) {
                    void formulario.handleSubmit();
                }
            }}
        >
            <formulario.Field name="nome" validators={LIMPAR_ERRO_SERVIDOR}>
                {(campo) => (
                    <Campo
                        id="conta-nova-nome"
                        rotulo="Nome de exibição"
                        name={campo.name}
                        autoComplete="off"
                        value={campo.state.value}
                        onBlur={campo.handleBlur}
                        onChange={(evento) => {
                            campo.handleChange(evento.target.value);
                        }}
                        erro={mensagemCampo(campo.state.meta.errors)}
                    />
                )}
            </formulario.Field>
            <formulario.Field name="email" validators={LIMPAR_ERRO_SERVIDOR}>
                {(campo) => (
                    <Campo
                        id="conta-nova-email"
                        rotulo="E-mail de login"
                        name={campo.name}
                        type="email"
                        autoComplete="off"
                        value={campo.state.value}
                        onBlur={campo.handleBlur}
                        onChange={(evento) => {
                            campo.handleChange(evento.target.value);
                        }}
                        erro={mensagemCampo(campo.state.meta.errors)}
                    />
                )}
            </formulario.Field>
            <formulario.Field name="perfil" validators={LIMPAR_ERRO_SERVIDOR}>
                {(campo) => (
                    <Selecao
                        id="conta-nova-perfil"
                        rotulo="Perfil"
                        name={campo.name}
                        opcoes={opcoesPerfil}
                        value={campo.state.value}
                        onBlur={campo.handleBlur}
                        onChange={(evento) => {
                            campo.handleChange(evento.target.value);
                        }}
                        erro={mensagemCampo(campo.state.meta.errors)}
                    />
                )}
            </formulario.Field>
            {perfis.isError && (
                <ErroLeitura
                    erro={comoErroEnvio(perfis.error)}
                    aoTentarDeNovo={() => void perfis.refetch()}
                />
            )}
            <formulario.Field name="senha" validators={LIMPAR_ERRO_SERVIDOR}>
                {(campo) => (
                    <Campo
                        id="conta-nova-senha"
                        rotulo="Senha inicial"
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
                        id="conta-nova-confirmacao"
                        rotulo="Confirme a senha"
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
            <p className="rounded border border-info-borda bg-info-fundo p-3 text-info">
                {AVISO_PROVISORIA}
            </p>
            <div role="alert" className="text-perigo-texto empty:hidden">
                {erroGeral !== null && <TextoErroAcao erro={erroGeral} />}
            </div>
            <formulario.Subscribe selector={(estado) => estado.isSubmitting}>
                {(enviando) => (
                    <>
                        {enviando && <IndicadorCarregamento rotulo="Criando a conta…" />}
                        <div className="flex flex-wrap items-center gap-3">
                            <Botao type="submit" disabled={enviando || bloqueado}>
                                Criar conta
                            </Botao>
                            <Link to="/contas" className="link">
                                Voltar para Contas
                            </Link>
                        </div>
                    </>
                )}
            </formulario.Subscribe>
        </form>
    );
}

/**
 * Criação de conta (`/contas/nova`): perfis só atribuíveis
 * (`assignable`, decidido pelo servidor), regras da senha e aviso dos 7 dias antes do envio,
 * validação igual à do servidor e erros do servidor no campo certo. Sucesso → aviso e detalhe.
 */
export function TelaCriarConta() {
    const permissoes = usePermissoesContas();
    if (permissoes.carregando) {
        return <IndicadorCarregamento />;
    }
    if (permissoes.erro !== null) {
        return <ErroLeitura erro={permissoes.erro} aoTentarDeNovo={permissoes.tentarDeNovo} />;
    }
    if (!permissoes.gerir) {
        return (
            <SemPermissaoContas
                titulo="Nova conta"
                explicacao="Sua conta não tem permissão para criar contas."
            />
        );
    }
    return (
        <section className="flex max-w-xl flex-col gap-4">
            <TituloTela>Nova conta</TituloTela>
            <Cartao>
                <FormularioCriacao />
            </Cartao>
        </section>
    );
}

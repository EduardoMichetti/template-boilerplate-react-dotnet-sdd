import { useForm } from '@tanstack/react-form';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useRef, useState, type ReactNode, type RefObject } from 'react';
import * as z from 'zod';
import type { ErroApi } from '../../api/categoriasErro';
import type { ComandoConta } from '../../api/ClienteApi';
import { opcoesPerfis } from '../../api/consultasPerfis';
import { useClienteApi } from '../../api/contextoClienteApi';
import { MOTIVOS_SITUACAO, rotuloAcao, rotuloMotivo } from '../../api/seletoresContas';
import type { AccountAction, AccountDetail, StatusReason } from '../../api/tipos';
import { IndicadorCarregamento } from '../../components/IndicadorCarregamento';
import { Botao } from '../../components/ui/Botao';
import { Campo } from '../../components/ui/Campo';
import { Selecao } from '../../components/ui/Selecao';
import { errosDeCampo, LIMPAR_ERRO_SERVIDOR, mensagemCampo } from '../settings/errosFormulario';
import { REGRAS_SENHA } from '../settings/politicaSenha';
import {
    esquemaEmail,
    esquemaNome,
    esquemaSenhaConfirmada,
    MENSAGEM_MOTIVO,
} from './esquemasConta';
import { CAMPOS_CONTRATO_CONTA, mensagemErroConta } from './mensagensErroConta';

/**
 * Passos das ações da conta dentro do diálogo: o formulário de cada ação, a
 * consequência acima do botão e "Voltar". A confirmação é o próprio passo: um clique envia.
 */

/** Ações que têm passo (Desbloquear envia direto do passo 1). */
export type AcaoComPasso = Exclude<AccountAction, 'unblock'>;

/** Título do passo de cada ação, com o nome da pessoa. */
export function tituloPasso(acao: AcaoComPasso, nome: string): string {
    switch (acao) {
        case 'correctData':
            return `Corrigir dados de ${nome}`;
        case 'changeProfile':
            return `Trocar o perfil de ${nome}`;
        case 'block':
            return `Bloquear ${nome}`;
        case 'deactivate':
            return `Desativar ${nome}`;
        case 'reactivate':
            return `Reativar ${nome}`;
        case 'resetPassword':
            return `Redefinir a senha de ${nome}`;
        case 'endSessions':
            return `Encerrar as sessões de ${nome}`;
    }
}

/** Envio de um comando pelo diálogo; devolve o erro (já tratado, salvo se `doCampo` o assumir). */
export type Executar = (
    comando: ComandoConta,
    doCampo?: (erro: ErroApi) => boolean,
) => Promise<ErroApi | null>;

export interface PropriedadesPasso {
    conta: AccountDetail;
    executar: Executar;
    /** Envio em andamento ou ação bloqueada pelo 429. */
    desabilitado: boolean;
    aoVoltar: () => void;
}

/**
 * Corpo de um passo: foco no primeiro campo ao abrir, ou em "Voltar" quando não há campo
 *.
 */
function Passo({
    voltar,
    children,
}: {
    voltar: RefObject<HTMLButtonElement | null>;
    children: ReactNode;
}) {
    const corpo = useRef<HTMLDivElement>(null);
    useEffect(() => {
        const campo = corpo.current?.querySelector<HTMLElement>('input, select');
        (campo ?? voltar.current)?.focus();
    }, [voltar]);
    return (
        <div ref={corpo} className="flex flex-col gap-4">
            {children}
        </div>
    );
}

/** Consequência da ação, entre o campo e o botão. */
function Consequencia({ children }: { children: ReactNode }) {
    return (
        <p className="rounded border border-aviso-borda bg-aviso-fundo p-3 text-aviso">
            {children}
        </p>
    );
}

function BotoesPasso({
    rotulo,
    desabilitado,
    aoVoltar,
    voltar,
}: {
    rotulo: string;
    desabilitado: boolean;
    aoVoltar: () => void;
    voltar: RefObject<HTMLButtonElement | null>;
}) {
    return (
        <div className="flex flex-wrap justify-end gap-3">
            <Botao ref={voltar} variante="secundaria" onClick={aoVoltar}>
                Voltar
            </Botao>
            <Botao type="submit" disabled={desabilitado}>
                {rotulo}
            </Botao>
        </div>
    );
}

const esquemaCorrecao = z.object({ nome: esquemaNome, email: esquemaEmail });

/** Corrigir nome e e-mail antes do primeiro acesso: envia só o que mudou. */
export function PassoCorrecao({ conta, executar, desabilitado, aoVoltar }: PropriedadesPasso) {
    const voltar = useRef<HTMLButtonElement>(null);
    const formulario = useForm({
        defaultValues: { nome: conta.displayName, email: conta.email },
        validators: { onSubmit: esquemaCorrecao },
        onSubmit: async ({ value, formApi }) => {
            const nome = value.nome.trim();
            const email = value.email.trim();
            const dados = {
                ...(nome === conta.displayName ? {} : { displayName: nome }),
                ...(email === conta.email ? {} : { email }),
            };
            if (Object.keys(dados).length === 0) {
                aoVoltar();
                return;
            }
            await executar({ acao: 'correctData', dados }, (erro) => {
                const propria = mensagemErroConta(erro);
                if (propria?.campo === 'email') {
                    formApi.setFieldMeta('email', (meta) => ({
                        ...meta,
                        errorMap: { ...meta.errorMap, onServer: propria.texto },
                    }));
                    return true;
                }
                if (erro.categoria !== 'entradaInvalida') {
                    return false;
                }
                const { campos, restante } = errosDeCampo(erro, CAMPOS_CONTRATO_CONTA);
                for (const campo of ['nome', 'email'] as const) {
                    const mensagem = campos[campo];
                    if (mensagem !== undefined) {
                        formApi.setFieldMeta(campo, (meta) => ({
                            ...meta,
                            errorMap: { ...meta.errorMap, onServer: mensagem },
                        }));
                    }
                }
                return !restante;
            });
        },
    });
    return (
        <Passo voltar={voltar}>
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
                            id="corrigir-nome"
                            rotulo="Nome de exibição"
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
                            id="corrigir-email"
                            rotulo="E-mail de login"
                            type="email"
                            value={campo.state.value}
                            onBlur={campo.handleBlur}
                            onChange={(evento) => {
                                campo.handleChange(evento.target.value);
                            }}
                            erro={mensagemCampo(campo.state.meta.errors)}
                        />
                    )}
                </formulario.Field>
                <BotoesPasso
                    rotulo="Salvar correção"
                    desabilitado={desabilitado}
                    aoVoltar={aoVoltar}
                    voltar={voltar}
                />
            </form>
        </Passo>
    );
}

/** Trocar perfil: perfis `assignable`; toda troca avisa que as sessões serão encerradas. */
export function PassoPerfil({ conta, executar, desabilitado, aoVoltar }: PropriedadesPasso) {
    const cliente = useClienteApi();
    const perfis = useQuery(opcoesPerfis(cliente));
    const voltar = useRef<HTMLButtonElement>(null);
    const atribuiveis = (perfis.data?.items ?? []).filter((perfil) => perfil.assignable);
    const [escolhido, definirEscolhido] = useState<string | null>(null);
    const valor =
        escolhido ??
        (atribuiveis.some((perfil) => perfil.code === conta.profile.code)
            ? conta.profile.code
            : (atribuiveis[0]?.code ?? ''));
    return (
        <Passo voltar={voltar}>
            <form
                noValidate
                className="flex flex-col gap-4"
                onSubmit={(evento) => {
                    evento.preventDefault();
                    if (valor !== '') {
                        void executar({ acao: 'changeProfile', perfil: valor });
                    }
                }}
            >
                {perfis.isPending && <IndicadorCarregamento rotulo="Carregando perfis…" />}
                <Selecao
                    id="trocar-perfil"
                    rotulo="Novo perfil"
                    opcoes={atribuiveis.map((perfil) => ({
                        valor: perfil.code,
                        rotulo: perfil.name,
                    }))}
                    value={valor}
                    onChange={(evento) => {
                        definirEscolhido(evento.target.value);
                    }}
                />
                <Consequencia>{`As sessões de ${conta.displayName} serão encerradas.`}</Consequencia>
                <BotoesPasso
                    rotulo="Trocar perfil"
                    desabilitado={valor === '' || desabilitado}
                    aoVoltar={aoVoltar}
                    voltar={voltar}
                />
            </form>
        </Passo>
    );
}

const TEXTOS_MOTIVO: Readonly<
    Record<'block' | 'deactivate', { campo: string; consequencia: string }>
> = {
    block: {
        campo: 'Motivo do bloqueio',
        consequencia:
            'As sessões serão encerradas e a pessoa não poderá entrar até ser desbloqueada.',
    },
    deactivate: {
        campo: 'Motivo da desativação',
        consequencia:
            'As sessões serão encerradas. O e-mail continua reservado; para voltar, reative a conta.',
    },
};

/** Bloquear ou desativar: motivo obrigatório da lista fixa. */
export function PassoMotivo({
    acao,
    executar,
    desabilitado,
    aoVoltar,
}: PropriedadesPasso & { acao: 'block' | 'deactivate' }) {
    const voltar = useRef<HTMLButtonElement>(null);
    const [motivo, definirMotivo] = useState<StatusReason | null>(null);
    const [erroMotivo, definirErroMotivo] = useState<string | undefined>(undefined);
    const textos = TEXTOS_MOTIVO[acao];
    return (
        <Passo voltar={voltar}>
            <form
                noValidate
                className="flex flex-col gap-4"
                onSubmit={(evento) => {
                    evento.preventDefault();
                    if (motivo === null) {
                        definirErroMotivo(MENSAGEM_MOTIVO);
                        return;
                    }
                    void executar({ acao, motivo });
                }}
            >
                <Selecao
                    id={`motivo-${acao}`}
                    rotulo={textos.campo}
                    opcoes={[
                        { valor: '', rotulo: 'Selecione o motivo' },
                        ...MOTIVOS_SITUACAO.map((valor) => ({
                            valor,
                            rotulo: rotuloMotivo(valor),
                        })),
                    ]}
                    value={motivo ?? ''}
                    erro={erroMotivo}
                    onChange={(evento) => {
                        definirMotivo(
                            MOTIVOS_SITUACAO.find((valor) => valor === evento.target.value) ?? null,
                        );
                        definirErroMotivo(undefined);
                    }}
                />
                <Consequencia>{textos.consequencia}</Consequencia>
                <BotoesPasso
                    rotulo={rotuloAcao(acao)}
                    desabilitado={desabilitado}
                    aoVoltar={aoVoltar}
                    voltar={voltar}
                />
            </form>
        </Passo>
    );
}

const esquemaProvisoria = esquemaSenhaConfirmada(
    'A senha provisória',
    'A confirmação precisa ser igual à senha provisória.',
);

/**
 * Reativar ou redefinir a senha: senha provisória nova com confirmação.
 * Redefinir mostra a consequência (encerra sessões); reativar não (o formulário já é explícito).
 * Falha limpa as senhas.
 */
export function PassoSenhaProvisoria({
    acao,
    executar,
    desabilitado,
    aoVoltar,
}: PropriedadesPasso & { acao: 'reactivate' | 'resetPassword' }) {
    const voltar = useRef<HTMLButtonElement>(null);
    const formulario = useForm({
        defaultValues: { senha: '', confirmacao: '' },
        validators: { onSubmit: esquemaProvisoria },
        onSubmit: async ({ value, formApi }) => {
            const erro = await executar({ acao, senha: value.senha }, (falha) => {
                if (falha.categoria !== 'entradaInvalida') {
                    return false;
                }
                const { campos, restante } = errosDeCampo(falha, CAMPOS_CONTRATO_CONTA);
                const mensagem = campos.senha;
                if (mensagem !== undefined) {
                    formApi.setFieldMeta('senha', (meta) => ({
                        ...meta,
                        errorMap: { ...meta.errorMap, onServer: mensagem },
                    }));
                }
                return !restante;
            });
            if (erro !== null) {
                for (const campo of ['senha', 'confirmacao'] as const) {
                    formApi.setFieldValue(campo, '', { dontValidate: true, dontUpdateMeta: true });
                }
            }
        },
    });
    return (
        <Passo voltar={voltar}>
            <form
                noValidate
                className="flex flex-col gap-4"
                onSubmit={(evento) => {
                    evento.preventDefault();
                    void formulario.handleSubmit();
                }}
            >
                <formulario.Field name="senha" validators={LIMPAR_ERRO_SERVIDOR}>
                    {(campo) => (
                        <Campo
                            id={`${acao}-senha`}
                            rotulo="Senha provisória"
                            type="password"
                            autoComplete="new-password"
                            ajuda={`${REGRAS_SENHA} A pessoa vai trocar esta senha no próximo acesso; ela vale por 7 dias.`}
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
                            id={`${acao}-confirmacao`}
                            rotulo="Confirme a senha provisória"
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
                {acao === 'resetPassword' && (
                    <Consequencia>
                        As sessões serão encerradas e a pessoa vai trocar a senha no próximo acesso.
                    </Consequencia>
                )}
                <BotoesPasso
                    rotulo={rotuloAcao(acao)}
                    desabilitado={desabilitado}
                    aoVoltar={aoVoltar}
                    voltar={voltar}
                />
            </form>
        </Passo>
    );
}

/** Encerrar sessões: só a consequência e o botão. */
export function PassoEncerrarSessoes({
    conta,
    executar,
    desabilitado,
    aoVoltar,
}: PropriedadesPasso) {
    const voltar = useRef<HTMLButtonElement>(null);
    return (
        <Passo voltar={voltar}>
            <form
                noValidate
                className="flex flex-col gap-4"
                onSubmit={(evento) => {
                    evento.preventDefault();
                    void executar({ acao: 'endSessions' });
                }}
            >
                <Consequencia>
                    {`Todas as sessões de ${conta.displayName} serão encerradas. A pessoa precisará entrar de novo.`}
                </Consequencia>
                <BotoesPasso
                    rotulo="Encerrar sessões"
                    desabilitado={desabilitado}
                    aoVoltar={aoVoltar}
                    voltar={voltar}
                />
            </form>
        </Passo>
    );
}

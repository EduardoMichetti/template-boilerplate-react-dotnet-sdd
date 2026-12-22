import { existsSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

/**
 * Ambiente sintético do E2E: lido de `infra/.env.e2e.playwright.local`, gerado
 * por `infra/scripts/preparar-acesso-local.ps1`, com variáveis do processo prevalecendo. Só origem,
 * tenant e credenciais sintéticas: para cada conta, a senha provisória da criação e a
 * definitiva, que o projeto `primeiro-acesso` grava pela interface antes dos specs.
 */
export const RAIZ_REPOSITORIO = join(dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
export const ROTEIRO = join(RAIZ_REPOSITORIO, 'infra', 'scripts', 'preparar-acesso-local.ps1');
const ARQUIVO_AMBIENTE = join(RAIZ_REPOSITORIO, 'infra', '.env.e2e.playwright.local');

function lerArquivoAmbiente(): Record<string, string> {
    if (!existsSync(ARQUIVO_AMBIENTE)) {
        return {};
    }
    const valores: Record<string, string> = {};
    for (const linha of readFileSync(ARQUIVO_AMBIENTE, 'utf8').split(/\r?\n/)) {
        if (linha.startsWith('#') || !linha.includes('=')) {
            continue;
        }
        const posicao = linha.indexOf('=');
        valores[linha.slice(0, posicao).trim()] = linha.slice(posicao + 1);
    }
    return valores;
}

const doArquivo = lerArquivoAmbiente();

function valor(chave: string, fonte: Record<string, string> = doArquivo): string {
    const encontrado = process.env[chave] ?? fonte[chave];
    if (encontrado === undefined || encontrado === '') {
        throw new Error(
            `Variável ${chave} ausente: rode "pwsh ./infra/scripts/preparar-acesso-local.ps1" antes do E2E.`,
        );
    }
    return encontrado;
}

export interface ContaSintetica {
    /** Sufixo das variáveis da conta (`E2E_EMAIL_<CHAVE>`). */
    chave: string;
    email: string;
    /** Senha definitiva (depois do primeiro acesso). */
    senha: string;
    /** Senha provisória da criação; a de `-NovaSenhaProvisoria` sai de {@link provisoriaAtual}. */
    provisoria: string;
    nome: string;
}

export interface AmbienteE2e {
    origem: string;
    idTenant: string;
    nomeEmpresa: string;
    contas: {
        a: ContaSintetica;
        b: ContaSintetica;
        /** Conta do spec de senha provisória: recebe provisória nova a cada execução. */
        c: ContaSintetica;
        tema: ContaSintetica;
        /** Perfil inexistente gravado pelo owner: nenhuma permissão. */
        sem: ContaSintetica;
        administrador: ContaSintetica;
        suporte: ContaSintetica;
    };
}

function conta(chave: string, nome: string): ContaSintetica {
    return {
        chave,
        email: valor(`E2E_EMAIL_${chave}`),
        senha: valor(`E2E_SENHA_${chave}`),
        provisoria: valor(`E2E_PROVISORIA_${chave}`),
        nome,
    };
}

let ambiente: AmbienteE2e | undefined;

/** Lido sob demanda: o `playwright.config.ts` pode carregar sem a stack preparada (ex.: `--list`). */
export function obterAmbiente(): AmbienteE2e {
    ambiente ??= {
        origem: valor('E2E_ORIGEM'),
        idTenant: valor('E2E_ID_TENANT'),
        nomeEmpresa: valor('E2E_NOME_EMPRESA'),
        contas: {
            a: conta('A', 'Pessoa A'),
            b: conta('B', 'Pessoa B'),
            c: conta('C', 'Pessoa C'),
            tema: conta('TEMA', 'Pessoa Tema'),
            sem: conta('SEM', 'Pessoa Sem Permissão'),
            administrador: conta('ADM', 'Administração do Cliente'),
            suporte: conta('SUP', 'Suporte do Mantenedor'),
        },
    };
    return ambiente;
}

/**
 * Provisória vigente da conta, relida do arquivo: `-NovaSenhaProvisoria` a troca durante a
 * execução, depois de o ambiente já ter sido lido.
 */
export function provisoriaAtual(contaSintetica: ContaSintetica): string {
    return valor(`E2E_PROVISORIA_${contaSintetica.chave}`, lerArquivoAmbiente());
}

/** Origem sem exigir o restante (para o `baseURL` da configuração). */
export function origemConfigurada(): string | undefined {
    return process.env.E2E_ORIGEM ?? doArquivo.E2E_ORIGEM;
}

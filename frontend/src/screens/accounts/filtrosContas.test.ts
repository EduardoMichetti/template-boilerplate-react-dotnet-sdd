import { describe, expect, it } from 'vitest';
import {
    comFiltros,
    comPagina,
    escreverFiltros,
    FILTROS_PADRAO,
    lerFiltros,
    paraFiltrosApi,
} from './filtrosContas';

function ler(consulta: string) {
    return lerFiltros(new URLSearchParams(consulta));
}

describe('filtrosContas — leitura do endereço', () => {
    it('endereço vazio → padrão (sem filtros, ordem por nome, página 1)', () => {
        // Arrange / Act
        const filtros = ler('');

        // Assert
        expect(filtros).toEqual(FILTROS_PADRAO);
        expect(FILTROS_PADRAO).toEqual({
            busca: '',
            situacao: null,
            perfil: null,
            acesso: null,
            ordem: 'nome',
            pagina: 1,
        });
    });

    it('valores válidos são lidos (busca aparada)', () => {
        // Arrange / Act
        const filtros = ler(
            'busca=%20ana%20&situacao=bloqueada&perfil=administrador&acesso=30&ordem=acesso&pagina=3',
        );

        // Assert
        expect(filtros).toEqual({
            busca: 'ana',
            situacao: 'bloqueada',
            perfil: 'administrador',
            acesso: '30',
            ordem: 'acesso',
            pagina: 3,
        });
    });

    it.each([
        ['situacao=suspensa', { situacao: null }],
        ['perfil=Perfil%20Invalido', { perfil: null }],
        ['acesso=60', { acesso: null }],
        ['ordem=email', { ordem: 'nome' }],
        [`busca=${'a'.repeat(121)}`, { busca: '' }],
    ] as const)('valor inválido vira o padrão: %s', (consulta, esperado) => {
        // Arrange / Act
        const filtros = ler(consulta);

        // Assert
        expect(filtros).toEqual({ ...FILTROS_PADRAO, ...esperado });
    });

    it.each(['0', '-1', 'um', '2.5', '1e3', '100001', ''])(
        'página inválida "%s" vira 1',
        (pagina) => {
            // Arrange / Act
            const filtros = ler(`pagina=${pagina}`);

            // Assert
            expect(filtros.pagina).toBe(1);
        },
    );
});

describe('filtrosContas — escrita e mudanças', () => {
    it('serialização estável: ordem fixa e sem os padrões', () => {
        // Arrange
        const filtros = {
            ...FILTROS_PADRAO,
            pagina: 2,
            ordem: 'acesso',
            acesso: 'nunca',
            perfil: 'usuario',
            situacao: 'ativa',
            busca: 'ana souza',
        } as const;

        // Act
        const texto = escreverFiltros(filtros).toString();

        // Assert
        expect(texto).toBe(
            'busca=ana+souza&situacao=ativa&perfil=usuario&acesso=nunca&ordem=acesso&pagina=2',
        );
        expect(escreverFiltros(FILTROS_PADRAO).toString()).toBe('');
        expect(lerFiltros(escreverFiltros(filtros))).toEqual(filtros);
    });

    it('mudar um filtro volta à página 1', () => {
        // Arrange
        const filtros = { ...FILTROS_PADRAO, pagina: 4 };

        // Act
        const mudados = comFiltros(filtros, { situacao: 'desativada' });

        // Assert
        expect(mudados).toEqual({ ...FILTROS_PADRAO, situacao: 'desativada', pagina: 1 });
    });

    it('mudar só a página mantém os filtros', () => {
        // Arrange
        const filtros = { ...FILTROS_PADRAO, busca: 'ana', pagina: 1 };

        // Act
        const mudados = comPagina(filtros, 2);

        // Assert
        expect(mudados).toEqual({ ...FILTROS_PADRAO, busca: 'ana', pagina: 2 });
    });

    it('conversão para os parâmetros do contrato', () => {
        // Arrange
        const filtros = {
            busca: 'ana',
            situacao: 'desativada',
            perfil: 'usuario',
            acesso: '90',
            ordem: 'acesso',
            pagina: 2,
        } as const;

        // Act
        const api = paraFiltrosApi(filtros);

        // Assert
        expect(api).toEqual({
            search: 'ana',
            status: 'deactivated',
            profile: 'usuario',
            lastAccess: 'over90',
            sort: 'lastAccess',
            page: 2,
        });
        expect(paraFiltrosApi({ ...FILTROS_PADRAO, acesso: 'nunca' })).toEqual({
            lastAccess: 'never',
        });
    });
});

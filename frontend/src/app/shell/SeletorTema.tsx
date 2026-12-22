import type { ThemePreference } from '../../api/tipos';

const OPCOES: readonly { valor: ThemePreference; rotulo: string }[] = [
    { valor: 'system', rotulo: 'Sistema' },
    { valor: 'light', rotulo: 'Claro' },
    { valor: 'dark', rotulo: 'Escuro' },
];

function ehPreferencia(valor: string): valor is ThemePreference {
    return OPCOES.some((opcao) => opcao.valor === valor);
}

interface PropriedadesSeletorTema {
    valor: ThemePreference;
    aoEscolher: (tema: ThemePreference) => void;
    /** A última gravação falhou e o tema voltou ao anterior. */
    falhou: boolean;
}

/**
 * Seletor "Tema" da barra do usuário: `<select>` nativo com rótulo visível
 * (Sistema, Claro, Escuro) e o valor atual. Fica na casca, sem Base UI no carregamento inicial.
 * Falha ao salvar aparece aqui, em `role="alert"`.
 */
export function SeletorTema({ valor, aoEscolher, falhou }: PropriedadesSeletorTema) {
    return (
        <div className="flex flex-col gap-1">
            <div className="flex items-center gap-2">
                <label htmlFor="seletor-tema" className="text-texto-suave">
                    Tema
                </label>
                <select
                    id="seletor-tema"
                    className="campo py-1"
                    value={valor}
                    onChange={(evento) => {
                        const escolhido = evento.target.value;
                        if (ehPreferencia(escolhido)) {
                            aoEscolher(escolhido);
                        }
                    }}
                >
                    {OPCOES.map((opcao) => (
                        <option key={opcao.valor} value={opcao.valor}>
                            {opcao.rotulo}
                        </option>
                    ))}
                </select>
            </div>
            {falhou && (
                <p role="alert" className="text-sm text-perigo-texto">
                    Não foi possível salvar o tema. Tente de novo.
                </p>
            )}
        </div>
    );
}

namespace Platform.Operations;

using Platform.Application.Access.Operations;
using Platform.Domain.Access;

/// <summary>
/// Tipos de comandos aceitos pelo host operacional. <c>permissao conceder</c> e
/// <c>permissao revogar</c> não têm tipo: o interpretador os recusa com <c>COMANDO_SUBSTITUIDO</c>.
/// </summary>
public enum TipoComandoOperacao
{
    ContaCriar,
    ContaDesativar,
    ContaReativar,
    ContaRedefinirSenha,
    ContaRevogarSessoes,
    ContaTrocarPerfil,
    ContaDesbloquear,
    SessaoLimpar,
    SessaoRevogarTodas,
    AcessoRevisar
}

/// <summary>
/// Requisição parseada de um comando operacional com argumentos validados.
/// </summary>
public sealed record RequisicaoComando(
    TipoComandoOperacao Tipo,
    Guid IdTenant,
    Guid IdAmbiente,
    Guid? IdUsuario = null,
    string? Email = null,
    string? NomeExibicao = null,
    string? CodigoPerfil = null,
    bool ContaSuporte = false,
    MotivoSituacaoConta? Motivo = null);

/// <summary>
/// Interpretador manual de linha de comando para o host operacional (sem biblioteca externa de CLI).
/// Valida verbos, parâmetros conhecidos, ausência de duplicatas, UUIDs não vazios e opções proibidas.
/// O perfil é conferido só no formato aqui; o catálogo efetivo é do caso de uso (<c>PERFIL_DESCONHECIDO</c>).
/// </summary>
public static class InterpretadorComandos
{
    private const string Suporte = "--suporte";

    private static readonly HashSet<string> ParametrosProibidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "--actor",
        "--senha",
        "--password",
        "--retencao-dias"
    };

    /// <summary>
    /// Interpreta os argumentos de linha de comando e retorna a requisição validada.
    /// </summary>
    /// <param name="args">Argumentos passados ao processo.</param>
    /// <returns>A requisição do comando.</returns>
    /// <exception cref="ArgumentException">Se os argumentos forem inválidos, ausentes, duplicados ou proibidos.</exception>
    public static RequisicaoComando Interpretar(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args.Length < 2)
        {
            throw new ArgumentException("Comando incompleto. É necessário informar verbo e ação (ex.: conta criar, sessao limpar).");
        }

        string verbo = args[0];
        string acao = args[1];

        if (verbo == "permissao" && acao is "conceder" or "revogar")
        {
            throw new ExcecaoComandoOperacao(
                ExcecaoComandoOperacao.ComandoSubstituido,
                $"O comando 'permissao {acao}' foi substituído pelos perfis: use conta trocar-perfil.");
        }

        TipoComandoOperacao tipo = (verbo, acao) switch
        {
            ("conta", "criar") => TipoComandoOperacao.ContaCriar,
            ("conta", "desativar") => TipoComandoOperacao.ContaDesativar,
            ("conta", "reativar") => TipoComandoOperacao.ContaReativar,
            ("conta", "redefinir-senha") => TipoComandoOperacao.ContaRedefinirSenha,
            ("conta", "revogar-sessoes") => TipoComandoOperacao.ContaRevogarSessoes,
            ("conta", "trocar-perfil") => TipoComandoOperacao.ContaTrocarPerfil,
            ("conta", "desbloquear") => TipoComandoOperacao.ContaDesbloquear,
            ("sessao", "limpar") => TipoComandoOperacao.SessaoLimpar,
            ("sessao", "revogar-todas") => TipoComandoOperacao.SessaoRevogarTodas,
            ("acesso", "revisar") => TipoComandoOperacao.AcessoRevisar,
            _ => throw new ArgumentException($"Comando '{verbo} {acao}' desconhecido.")
        };

        Dictionary<string, string> parametros = [];
        for (int i = 2; i < args.Length; i++)
        {
            string arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Argumento inesperado '{arg}'. Parâmetros devem iniciar com '--'.");
            }

            if (ParametrosProibidos.Contains(arg))
            {
                throw new ArgumentException($"O parâmetro '{arg}' é expressamente proibido.");
            }

            if (parametros.ContainsKey(arg))
            {
                throw new ArgumentException($"O parâmetro '{arg}' foi informado mais de uma vez.");
            }

            // Única opção sem valor.
            if (arg == Suporte)
            {
                parametros[arg] = string.Empty;
                continue;
            }

            if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"O parâmetro '{arg}' exige um valor.");
            }

            parametros[arg] = args[++i];
        }

        Guid idTenant = ObterGuidObrigatorio(parametros, "--id-tenant");
        Guid idAmbiente = ObterGuidObrigatorio(parametros, "--id-ambiente");

        switch (tipo)
        {
            case TipoComandoOperacao.ContaCriar:
                {
                    ValidarApenasParametrosPermitidos(parametros, ["--id-tenant", "--id-ambiente", "--email", "--nome-exibicao", "--perfil", Suporte]);
                    string email = ObterStringObrigatoria(parametros, "--email");
                    string nomeExibicao = ObterStringObrigatoria(parametros, "--nome-exibicao");
                    return new RequisicaoComando(
                        tipo, idTenant, idAmbiente, Email: email, NomeExibicao: nomeExibicao,
                        CodigoPerfil: ObterPerfil(parametros), ContaSuporte: parametros.ContainsKey(Suporte));
                }

            case TipoComandoOperacao.ContaTrocarPerfil:
                {
                    ValidarApenasParametrosPermitidos(parametros, ["--id-tenant", "--id-ambiente", "--id-usuario", "--perfil"]);
                    Guid idUsuario = ObterGuidObrigatorio(parametros, "--id-usuario");
                    return new RequisicaoComando(tipo, idTenant, idAmbiente, IdUsuario: idUsuario, CodigoPerfil: ObterPerfil(parametros));
                }

            case TipoComandoOperacao.ContaDesativar:
                {
                    ValidarApenasParametrosPermitidos(parametros, ["--id-tenant", "--id-ambiente", "--id-usuario", "--motivo"]);
                    Guid idUsuario = ObterGuidObrigatorio(parametros, "--id-usuario");
                    return new RequisicaoComando(tipo, idTenant, idAmbiente, IdUsuario: idUsuario, Motivo: ObterMotivo(parametros));
                }

            case TipoComandoOperacao.ContaDesbloquear:
            case TipoComandoOperacao.ContaReativar:
            case TipoComandoOperacao.ContaRedefinirSenha:
            case TipoComandoOperacao.ContaRevogarSessoes:
                {
                    ValidarApenasParametrosPermitidos(parametros, ["--id-tenant", "--id-ambiente", "--id-usuario"]);
                    Guid idUsuario = ObterGuidObrigatorio(parametros, "--id-usuario");
                    return new RequisicaoComando(tipo, idTenant, idAmbiente, IdUsuario: idUsuario);
                }

            case TipoComandoOperacao.SessaoLimpar:
            case TipoComandoOperacao.SessaoRevogarTodas:
            case TipoComandoOperacao.AcessoRevisar:
                {
                    ValidarApenasParametrosPermitidos(parametros, ["--id-tenant", "--id-ambiente"]);
                    return new RequisicaoComando(tipo, idTenant, idAmbiente);
                }

            default:
                throw new ArgumentException($"Tipo de comando '{tipo}' não suportado.");
        }
    }

    private static string ObterPerfil(Dictionary<string, string> parametros)
    {
        string perfil = ObterStringObrigatoria(parametros, "--perfil");
        if (!CodigosPerfil.FormatoValido(perfil))
        {
            throw new ArgumentException($"O perfil '{perfil}' está fora do formato do catálogo.");
        }

        return perfil;
    }

    private static MotivoSituacaoConta? ObterMotivo(Dictionary<string, string> parametros)
    {
        if (!parametros.TryGetValue("--motivo", out string? valor))
        {
            return null;
        }

        return ValoresCliConta.TentarLerMotivo(valor, out MotivoSituacaoConta motivo)
            ? motivo
            : throw new ExcecaoComandoOperacao(
                ExcecaoComandoOperacao.MotivoDesconhecido,
                $"Motivo '{valor}' desconhecido; use {string.Join(", ", ValoresCliConta.ValoresMotivo)}.");
    }

    private static Guid ObterGuidObrigatorio(Dictionary<string, string> parametros, string nomeParametro)
    {
        if (!parametros.TryGetValue(nomeParametro, out string? valor))
        {
            throw new ArgumentException($"O parâmetro obrigatório '{nomeParametro}' não foi informado.");
        }

        if (!Guid.TryParse(valor, out Guid guid) || guid == Guid.Empty)
        {
            throw new ArgumentException($"O parâmetro '{nomeParametro}' deve ser um UUID válido e não vazio.");
        }

        return guid;
    }

    private static string ObterStringObrigatoria(Dictionary<string, string> parametros, string nomeParametro)
    {
        if (!parametros.TryGetValue(nomeParametro, out string? valor) || string.IsNullOrWhiteSpace(valor))
        {
            throw new ArgumentException($"O parâmetro obrigatório '{nomeParametro}' não foi informado ou está vazio.");
        }

        return valor;
    }

    private static void ValidarApenasParametrosPermitidos(Dictionary<string, string> parametros, string[] permitidos)
    {
        HashSet<string> conjuntoPermitidos = new(permitidos, StringComparer.OrdinalIgnoreCase);
        foreach (string param in parametros.Keys)
        {
            if (!conjuntoPermitidos.Contains(param))
            {
                throw new ArgumentException($"Parâmetro não reconhecido para este comando: '{param}'.");
            }
        }
    }
}

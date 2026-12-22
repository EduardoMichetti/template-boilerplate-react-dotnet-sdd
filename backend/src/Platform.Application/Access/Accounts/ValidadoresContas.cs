namespace Platform.Application.Access.Accounts;

using System.Globalization;
using FluentValidation;
using Platform.Domain.Access;

/// <summary>
/// Formato de <see cref="RequisicaoCriarConta"/>: o perfil só no formato; se existe, decide a regra.
/// </summary>
public sealed class ValidadorRequisicaoCriarConta : AbstractValidator<RequisicaoCriarConta>
{
    /// <summary>
    /// Cria as regras.
    /// </summary>
    public ValidadorRequisicaoCriarConta()
    {
        RuleFor(r => r.NomeExibicao).NomeExibicao();
        RuleFor(r => r.Email).EmailConta();
        RuleFor(r => r.Perfil).Must(CodigosPerfil.FormatoValido).WithMessage(ParametrosListaContas.MensagemPerfil);
        RuleFor(r => r.Senha).Cascade(CascadeMode.Stop).PoliticaSenha("A senha");
    }
}

/// <summary>
/// Formato de <see cref="RequisicaoCorrigirConta"/>: ao menos um campo; os presentes, no formato.
/// </summary>
public sealed class ValidadorRequisicaoCorrigirConta : AbstractValidator<RequisicaoCorrigirConta>
{
    /// <summary>
    /// Cria as regras.
    /// </summary>
    public ValidadorRequisicaoCorrigirConta()
    {
        RuleFor(r => r)
            .Must(r => r.NomeExibicao is not null || r.Email is not null)
            .OverridePropertyName("$")
            .WithMessage("Informe o nome de exibição, o e-mail ou os dois.");
        RuleFor(r => r.NomeExibicao!).NomeExibicao().When(r => r.NomeExibicao is not null);
        RuleFor(r => r.Email).EmailConta().When(r => r.Email is not null);
    }
}

/// <summary>
/// Formato de <see cref="RequisicaoTrocarPerfilConta"/>.
/// </summary>
public sealed class ValidadorRequisicaoTrocarPerfilConta : AbstractValidator<RequisicaoTrocarPerfilConta>
{
    /// <summary>
    /// Cria as regras.
    /// </summary>
    public ValidadorRequisicaoTrocarPerfilConta()
    {
        RuleFor(r => r.Perfil).Must(CodigosPerfil.FormatoValido).WithMessage(ParametrosListaContas.MensagemPerfil);
    }
}

/// <summary>
/// Formato de <see cref="RequisicaoMotivoSituacaoConta"/>: só os valores do contrato.
/// </summary>
public sealed class ValidadorRequisicaoMotivoSituacaoConta : AbstractValidator<RequisicaoMotivoSituacaoConta>
{
    /// <summary>
    /// Cria as regras.
    /// </summary>
    public ValidadorRequisicaoMotivoSituacaoConta()
    {
        RuleFor(r => r.Motivo)
            .Must(m => ValoresContratoConta.TentarLerMotivo(m, out _))
            .WithMessage("O motivo deve ser dismissal, leave, suspectedMisuse ou other.");
    }
}

/// <summary>
/// Formato de <see cref="RequisicaoSenhaProvisoria"/>.
/// </summary>
public sealed class ValidadorRequisicaoSenhaProvisoria : AbstractValidator<RequisicaoSenhaProvisoria>
{
    /// <summary>
    /// Cria as regras.
    /// </summary>
    public ValidadorRequisicaoSenhaProvisoria()
    {
        RuleFor(r => r.Senha).Cascade(CascadeMode.Stop).PoliticaSenha("A senha provisória");
    }
}

/// <summary>
/// Formato de <see cref="RequisicaoListarContas"/>: valores do contrato e números inteiros nos
/// limites. Parâmetro ausente usa o padrão.
/// </summary>
public sealed class ValidadorRequisicaoListarContas : AbstractValidator<RequisicaoListarContas>
{
    /// <summary>
    /// Cria as regras.
    /// </summary>
    public ValidadorRequisicaoListarContas()
    {
        RuleFor(r => r.Busca)
            .Must(b => !string.IsNullOrWhiteSpace(b) && b.Trim().Length <= ParametrosListaContas.TamanhoMaximoBusca)
            .When(r => r.Busca is not null)
            .WithMessage($"A busca deve ter de 1 a {ParametrosListaContas.TamanhoMaximoBusca} caracteres.");
        RuleFor(r => r.Situacao)
            .Must(s => ValoresContratoConta.TentarLerSituacaoConta(s, out _))
            .When(r => r.Situacao is not null)
            .WithMessage("A situação deve ser active, blocked ou deactivated.");
        RuleFor(r => r.Perfil)
            .Must(CodigosPerfil.FormatoValido)
            .When(r => r.Perfil is not null)
            .WithMessage(ParametrosListaContas.MensagemPerfil);
        RuleFor(r => r.UltimoAcesso)
            .Must(u => ValoresContratoConta.TentarLerFiltroUltimoAcesso(u, out _))
            .When(r => r.UltimoAcesso is not null)
            .WithMessage("O último acesso deve ser never, over30 ou over90.");
        RuleFor(r => r.Ordem)
            .Must(o => ValoresContratoConta.TentarLerOrdemContas(o, out _))
            .When(r => r.Ordem is not null)
            .WithMessage("A ordem deve ser name ou lastAccess.");
        RuleFor(r => r.Pagina)
            .Must(p => ParametrosListaContas.InteiroEntre(p, 1, ParametrosListaContas.PaginaMaxima))
            .When(r => r.Pagina is not null)
            .WithMessage($"A página deve ser um inteiro de 1 a {ParametrosListaContas.PaginaMaxima}.");
        RuleFor(r => r.TamanhoPagina)
            .Must(p => ParametrosListaContas.InteiroEntre(p, 1, ParametrosListaContas.TamanhoPaginaMaximo))
            .When(r => r.TamanhoPagina is not null)
            .WithMessage($"O tamanho da página deve ser um inteiro de 1 a {ParametrosListaContas.TamanhoPaginaMaximo}.");
    }
}

/// <summary>
/// Limites e leitura dos parâmetros da lista de contas, compartilhados pelo validador e pelo caso de uso.
/// </summary>
public static class ParametrosListaContas
{
    /// <summary>Tamanho máximo da busca.</summary>
    public const int TamanhoMaximoBusca = 120;

    /// <summary>Maior página aceita.</summary>
    public const int PaginaMaxima = 100_000;

    /// <summary>Maior tamanho de página aceito.</summary>
    public const int TamanhoPaginaMaximo = 100;

    /// <summary>Tamanho de página quando ausente.</summary>
    public const int TamanhoPaginaPadrao = 20;

    /// <summary>Mensagem de formato do código de perfil.</summary>
    public const string MensagemPerfil = "O perfil deve ter de 1 a 64 caracteres: letras minúsculas, dígitos e hífen, começando por letra.";

    /// <summary>
    /// Inteiro decimal sem sinal nem separadores, dentro dos limites.
    /// </summary>
    /// <param name="valor">Texto recebido.</param>
    /// <param name="minimo">Mínimo.</param>
    /// <param name="maximo">Máximo.</param>
    /// <returns><c>true</c> quando é inteiro nos limites.</returns>
    public static bool InteiroEntre(string? valor, int minimo, int maximo) =>
        int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out int numero) && numero >= minimo && numero <= maximo;

    /// <summary>
    /// Filtro e página a partir dos parâmetros já validados, com os padrões aplicados.
    /// </summary>
    /// <param name="requisicao">Parâmetros validados.</param>
    /// <returns>Filtro.</returns>
    /// <exception cref="ArgumentException">Parâmetro fora do contrato que chegou sem validação.</exception>
    public static FiltroContas ParaFiltro(RequisicaoListarContas requisicao)
    {
        ArgumentNullException.ThrowIfNull(requisicao);
        SituacaoConta? situacao = null;
        if (requisicao.Situacao is not null)
        {
            situacao = ValoresContratoConta.TentarLerSituacaoConta(requisicao.Situacao, out SituacaoConta lida) ? lida : throw ForaDoContrato();
        }

        FiltroUltimoAcesso? ultimoAcesso = null;
        if (requisicao.UltimoAcesso is not null)
        {
            ultimoAcesso = ValoresContratoConta.TentarLerFiltroUltimoAcesso(requisicao.UltimoAcesso, out FiltroUltimoAcesso lido) ? lido : throw ForaDoContrato();
        }

        OrdemContas ordem = OrdemContas.Nome;
        if (requisicao.Ordem is not null && !ValoresContratoConta.TentarLerOrdemContas(requisicao.Ordem, out ordem))
        {
            throw ForaDoContrato();
        }

        return new FiltroContas(
            requisicao.Busca?.Trim(),
            situacao,
            requisicao.Perfil,
            ultimoAcesso,
            ordem,
            Numero(requisicao.Pagina, 1),
            Numero(requisicao.TamanhoPagina, TamanhoPaginaPadrao));
    }

    private static int Numero(string? valor, int padrao) =>
        valor is null ? padrao : int.Parse(valor, NumberStyles.None, CultureInfo.InvariantCulture);

    private static ArgumentException ForaDoContrato() =>
        new("Parâmetro da lista de contas fora do contrato chegou ao caso de uso sem validação.", "requisicao");
}

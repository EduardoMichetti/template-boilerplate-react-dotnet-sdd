namespace Platform.Application.Access.Accounts;

using FluentValidation;

/// <summary>
/// Regras de formato compartilhadas pelas requisições de contas, sem banco nem relógio e sem ecoar valor.
/// </summary>
public static class RegrasFormatoConta
{
    /// <summary>Tamanho mínimo da senha (o mesmo do Identity).</summary>
    public const int TamanhoMinimoSenha = 12;

    /// <summary>Tamanho máximo da senha (o mesmo do <c>ValidadorTamanhoMaximoSenha</c>).</summary>
    public const int TamanhoMaximoSenha = 128;

    /// <summary>Tamanho máximo do nome de exibição depois de aparar.</summary>
    public const int TamanhoMaximoNome = 120;

    /// <summary>Tamanho máximo do e-mail depois de aparar.</summary>
    public const int TamanhoMaximoEmail = 254;

    /// <summary>
    /// Política de senha: 12 a 128 caracteres, com maiúscula, minúscula, dígito e símbolo. Usar depois de
    /// <c>Cascade(CascadeMode.Stop)</c>, para um erro por campo.
    /// </summary>
    /// <typeparam name="T">Requisição.</typeparam>
    /// <param name="regra">Regra da propriedade.</param>
    /// <param name="rotulo">Início das mensagens (<c>A nova senha</c> na própria conta, <c>A senha</c> nas contas).</param>
    /// <returns>A regra configurada.</returns>
    public static IRuleBuilderOptions<T, string> PoliticaSenha<T>(this IRuleBuilder<T, string> regra, string rotulo = "A nova senha") =>
        regra
            .NotEmpty().WithMessage($"{rotulo} deve ser informada.")
            .Length(TamanhoMinimoSenha, TamanhoMaximoSenha).WithMessage($"{rotulo} deve ter de {TamanhoMinimoSenha} a {TamanhoMaximoSenha} caracteres.")
            .Must(s => s.Any(char.IsUpper)).WithMessage($"{rotulo} deve ter ao menos uma letra maiúscula.")
            .Must(s => s.Any(char.IsLower)).WithMessage($"{rotulo} deve ter ao menos uma letra minúscula.")
            .Must(s => s.Any(char.IsDigit)).WithMessage($"{rotulo} deve ter ao menos um dígito.")
            .Must(s => s.Any(c => !char.IsLetterOrDigit(c))).WithMessage($"{rotulo} deve ter ao menos um símbolo.");

    /// <summary>
    /// Nome de exibição obrigatório, de 1 a 120 caracteres depois de aparar.
    /// </summary>
    /// <typeparam name="T">Requisição.</typeparam>
    /// <param name="regra">Regra da propriedade.</param>
    /// <returns>A regra configurada.</returns>
    public static IRuleBuilderOptions<T, string> NomeExibicao<T>(this IRuleBuilder<T, string> regra) =>
        regra
            .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length <= TamanhoMaximoNome)
            .WithMessage($"O nome de exibição deve ter de 1 a {TamanhoMaximoNome} caracteres.");

    /// <summary>
    /// E-mail de acesso de 1 a 254 caracteres depois de aparar, sem espaços, com um único <c>@</c> entre partes
    /// não vazias e ponto no domínio. A mensagem não ecoa o valor.
    /// </summary>
    /// <typeparam name="T">Requisição.</typeparam>
    /// <param name="regra">Regra da propriedade.</param>
    /// <returns>A regra configurada.</returns>
    public static IRuleBuilderOptions<T, string?> EmailConta<T>(this IRuleBuilder<T, string?> regra) =>
        regra
            .Must(EmailNoFormato)
            .WithMessage($"O e-mail deve ter de 1 a {TamanhoMaximoEmail} caracteres, no formato nome@dominio.");

    /// <summary>
    /// Formato simples do e-mail de acesso; a unicidade fica com o banco.
    /// </summary>
    /// <param name="email">Valor recebido.</param>
    /// <returns><c>true</c> quando está no formato.</returns>
    public static bool EmailNoFormato(string? email)
    {
        string aparado = email?.Trim() ?? string.Empty;
        if (aparado.Length is 0 or > TamanhoMaximoEmail || aparado.Any(char.IsWhiteSpace))
        {
            return false;
        }

        int arroba = aparado.IndexOf('@', StringComparison.Ordinal);
        if (arroba <= 0 || arroba != aparado.LastIndexOf('@') || arroba == aparado.Length - 1)
        {
            return false;
        }

        string dominio = aparado[(arroba + 1)..];
        return dominio.IndexOf('.', StringComparison.Ordinal) > 0 && !dominio.EndsWith('.');
    }
}

/// <summary>
/// Formato de <see cref="RequisicaoTrocarPropriaSenha"/>.
/// </summary>
public sealed class ValidadorRequisicaoTrocarPropriaSenha : AbstractValidator<RequisicaoTrocarPropriaSenha>
{
    /// <summary>
    /// Cria as regras.
    /// </summary>
    public ValidadorRequisicaoTrocarPropriaSenha()
    {
        RuleFor(r => r.SenhaAtual)
            .Must(s => !string.IsNullOrEmpty(s) && s.Length <= RegrasFormatoConta.TamanhoMaximoSenha)
            .WithMessage($"A senha atual deve ter de 1 a {RegrasFormatoConta.TamanhoMaximoSenha} caracteres.");

        RuleFor(r => r.NovaSenha).Cascade(CascadeMode.Stop).PoliticaSenha();
    }
}

/// <summary>
/// Formato de <see cref="RequisicaoAtualizarMinhaConta"/>.
/// </summary>
public sealed class ValidadorRequisicaoAtualizarMinhaConta : AbstractValidator<RequisicaoAtualizarMinhaConta>
{
    /// <summary>
    /// Cria as regras.
    /// </summary>
    public ValidadorRequisicaoAtualizarMinhaConta()
    {
        RuleFor(r => r.NomeExibicao).NomeExibicao();
    }
}

/// <summary>
/// Formato de <see cref="RequisicaoPreferenciaTema"/>: só os valores do contrato.
/// </summary>
public sealed class ValidadorRequisicaoPreferenciaTema : AbstractValidator<RequisicaoPreferenciaTema>
{
    /// <summary>
    /// Cria as regras.
    /// </summary>
    public ValidadorRequisicaoPreferenciaTema()
    {
        RuleFor(r => r.Tema)
            .Must(t => ValoresContratoConta.TentarLerPreferenciaTema(t, out _))
            .WithMessage("O tema deve ser system, light ou dark.");
    }
}

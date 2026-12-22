namespace App.Api.Accounts;

using System.Text.Json.Serialization;
using App.Api.Access;
using Microsoft.AspNetCore.Mvc;
using Platform.Application.Access;
using Platform.Application.Access.Accounts;
using Platform.Domain.Access;

/// <summary>
/// Parâmetros de <c>GET /api/v1/accounts</c> com os nomes do contrato, crus como vieram na query: o filtro de
/// validação monta <see cref="RequisicaoListarContas"/> e responde 400 com o nome do parâmetro.
/// </summary>
public sealed class ParametrosConsultaContas
{
    /// <summary>Busca por nome ou e-mail.</summary>
    [FromQuery(Name = "search")]
    public string? Busca { get; set; }

    /// <summary>Situação.</summary>
    [FromQuery(Name = "status")]
    public string? Situacao { get; set; }

    /// <summary>Perfil.</summary>
    [FromQuery(Name = "profile")]
    public string? Perfil { get; set; }

    /// <summary>Último acesso.</summary>
    [FromQuery(Name = "lastAccess")]
    public string? UltimoAcesso { get; set; }

    /// <summary>Ordem.</summary>
    [FromQuery(Name = "sort")]
    public string? Ordem { get; set; }

    /// <summary>Página.</summary>
    [FromQuery(Name = "page")]
    public string? Pagina { get; set; }

    /// <summary>Tamanho da página.</summary>
    [FromQuery(Name = "pageSize")]
    public string? TamanhoPagina { get; set; }

    /// <summary>
    /// Requisição da Application com os mesmos valores.
    /// </summary>
    /// <returns>Requisição a validar.</returns>
    public RequisicaoListarContas ParaRequisicao() =>
        new()
        {
            Busca = Busca,
            Situacao = Situacao,
            Perfil = Perfil,
            UltimoAcesso = UltimoAcesso,
            Ordem = Ordem,
            Pagina = Pagina,
            TamanhoPagina = TamanhoPagina,
        };
}

/// <summary>
/// <c>AccountPage</c> do contrato.
/// </summary>
/// <param name="Itens">Contas da página.</param>
/// <param name="Pagina">Página.</param>
/// <param name="TamanhoPagina">Itens por página.</param>
/// <param name="TotalItens">Total que atende aos filtros.</param>
/// <param name="TotalPaginas">Total de páginas.</param>
public sealed record RespostaPaginaContas(
    [property: JsonPropertyName("items")] IReadOnlyList<RespostaResumoConta> Itens,
    [property: JsonPropertyName("page")] int Pagina,
    [property: JsonPropertyName("pageSize")] int TamanhoPagina,
    [property: JsonPropertyName("totalItems")] int TotalItens,
    [property: JsonPropertyName("totalPages")] int TotalPaginas);

/// <summary>
/// <c>AccountSummary</c> do contrato.
/// </summary>
/// <param name="Id">Conta.</param>
/// <param name="NomeExibicao">Nome de exibição.</param>
/// <param name="Email">E-mail de acesso.</param>
/// <param name="Perfil">Perfil.</param>
/// <param name="Situacao">Situação derivada.</param>
/// <param name="BloqueioTemporarioAte">Fim do bloqueio temporário vigente.</param>
/// <param name="Suporte">Conta de suporte.</param>
/// <param name="SituacaoSenha">Situação da senha.</param>
/// <param name="CriadaEm">Criação.</param>
/// <param name="UltimoAcessoEm">Último acesso registrado.</param>
/// <param name="EstadoUltimoAcesso">Estado do último acesso.</param>
public sealed record RespostaResumoConta(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("displayName")] string NomeExibicao,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("profile")] RespostaResumoPerfil Perfil,
    [property: JsonPropertyName("status")] string Situacao,
    [property: JsonPropertyName("temporaryBlockUntil")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DateTimeOffset? BloqueioTemporarioAte,
    [property: JsonPropertyName("isSupport")] bool Suporte,
    [property: JsonPropertyName("passwordStatus")] string SituacaoSenha,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CriadaEm,
    [property: JsonPropertyName("lastAccessAt")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DateTimeOffset? UltimoAcessoEm,
    [property: JsonPropertyName("lastAccessState")] string EstadoUltimoAcesso)
{
    /// <summary>
    /// Converte a conta apresentada.
    /// </summary>
    /// <param name="conta">Conta.</param>
    /// <returns>Resumo.</returns>
    public static RespostaResumoConta De(ContaApresentada conta)
    {
        ArgumentNullException.ThrowIfNull(conta);
        DadosConta dados = conta.Dados;
        return new RespostaResumoConta(
            dados.IdUsuario,
            dados.NomeExibicao,
            dados.Email,
            new RespostaResumoPerfil(dados.CodigoPerfil, conta.NomePerfil),
            conta.Situacao.ParaContrato(),
            conta.BloqueioTemporarioAte,
            dados.ContaSuporte,
            conta.SituacaoSenha.ParaContrato(),
            dados.CriadoEm,
            dados.UltimoAcessoEm,
            conta.EstadoUltimoAcesso.ParaContrato());
    }
}

/// <summary>
/// <c>AccountDetail</c> do contrato: o resumo, os bloqueios e motivos, o primeiro acesso, a provisória e as ações
/// que a conta autenticada pode fazer agora.
/// </summary>
/// <param name="Id">Conta.</param>
/// <param name="NomeExibicao">Nome de exibição.</param>
/// <param name="Email">E-mail de acesso.</param>
/// <param name="Perfil">Perfil.</param>
/// <param name="Situacao">Situação derivada.</param>
/// <param name="BloqueioTemporarioAte">Fim do bloqueio temporário vigente.</param>
/// <param name="Suporte">Conta de suporte.</param>
/// <param name="SituacaoSenha">Situação da senha.</param>
/// <param name="CriadaEm">Criação.</param>
/// <param name="UltimoAcessoEm">Último acesso registrado.</param>
/// <param name="EstadoUltimoAcesso">Estado do último acesso.</param>
/// <param name="BloqueioAdministrativo">Bloqueio administrativo vigente.</param>
/// <param name="MotivoBloqueio">Motivo do bloqueio administrativo.</param>
/// <param name="MotivoDesativacao">Motivo da desativação.</param>
/// <param name="PrimeiroAcessoConcluido">Já trocou a provisória da criação.</param>
/// <param name="SenhaProvisoriaAte">Vencimento da provisória.</param>
/// <param name="AlteradaEm">Última alteração.</param>
/// <param name="AcoesDisponiveis">Ações disponíveis, na ordem do contrato.</param>
public sealed record RespostaDetalheConta(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("displayName")] string NomeExibicao,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("profile")] RespostaResumoPerfil Perfil,
    [property: JsonPropertyName("status")] string Situacao,
    [property: JsonPropertyName("temporaryBlockUntil")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DateTimeOffset? BloqueioTemporarioAte,
    [property: JsonPropertyName("isSupport")] bool Suporte,
    [property: JsonPropertyName("passwordStatus")] string SituacaoSenha,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CriadaEm,
    [property: JsonPropertyName("lastAccessAt")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DateTimeOffset? UltimoAcessoEm,
    [property: JsonPropertyName("lastAccessState")] string EstadoUltimoAcesso,
    [property: JsonPropertyName("administrativeBlock")] bool BloqueioAdministrativo,
    [property: JsonPropertyName("blockReason")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? MotivoBloqueio,
    [property: JsonPropertyName("deactivationReason")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? MotivoDesativacao,
    [property: JsonPropertyName("firstAccessCompleted")] bool PrimeiroAcessoConcluido,
    [property: JsonPropertyName("provisionalPasswordExpiresAt")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DateTimeOffset? SenhaProvisoriaAte,
    [property: JsonPropertyName("updatedAt")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DateTimeOffset? AlteradaEm,
    [property: JsonPropertyName("availableActions")] IReadOnlyList<string> AcoesDisponiveis)
{
    /// <summary>
    /// Converte a conta apresentada.
    /// </summary>
    /// <param name="conta">Conta.</param>
    /// <returns>Detalhe.</returns>
    public static RespostaDetalheConta De(ContaApresentada conta)
    {
        ArgumentNullException.ThrowIfNull(conta);
        RespostaResumoConta resumo = RespostaResumoConta.De(conta);
        DadosConta dados = conta.Dados;
        return new RespostaDetalheConta(
            resumo.Id,
            resumo.NomeExibicao,
            resumo.Email,
            resumo.Perfil,
            resumo.Situacao,
            resumo.BloqueioTemporarioAte,
            resumo.Suporte,
            resumo.SituacaoSenha,
            resumo.CriadaEm,
            resumo.UltimoAcessoEm,
            resumo.EstadoUltimoAcesso,
            dados.BloqueadaEm is not null,
            dados.MotivoBloqueio?.ParaContrato(),
            dados.MotivoDesativacao?.ParaContrato(),
            dados.PrimeiroAcessoConcluido,
            dados.SenhaProvisoriaAte,
            dados.AlteradoEm,
            [.. conta.AcoesDisponiveis.Select(a => a.ParaContrato())]);
    }
}

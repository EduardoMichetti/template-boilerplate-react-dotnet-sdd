namespace Platform.Application.Access.Operations;

using Platform.Application.Access.Operations.Ports;
using Platform.Application.Access.Ports;
using Platform.Application.Auditing;
using Platform.Domain.Access;
using Platform.Domain.Identifiers;

/// <summary>
/// Caso de uso de <c>conta criar</c>: perfil obrigatório do catálogo efetivo,
/// <c>--suporte</c> só com administrador, senha lida por prompt ou pipe e gravada como provisória
/// (+<see cref="RegrasSenhaProvisoria.Validade"/>), <c>PrimeiroAcessoConcluido = false</c>.
/// </summary>
public sealed class CasoUsoCriarConta(
    ExecucaoAcaoContaOperador execucao,
    IManutencaoContas manutencaoContas,
    IProvedorSenha provedorSenha,
    ICatalogoPerfis catalogoPerfis,
    IContextoOperacao contextoOperacao)
{
    /// <summary>
    /// Executa a criação da conta.
    /// </summary>
    public Task<ResultadoOperacao> ExecutarAsync(
        Guid idTenant,
        Guid idAmbiente,
        string email,
        string nomeExibicao,
        string codigoPerfil,
        bool contaSuporte,
        CancellationToken tokenCancelamento = default)
    {
        Guid idUsuario = IdentificadorV7.Gerar(contextoOperacao.InstanteOperacao);
        return execucao.ExecutarAsync(
            new AcaoContaOperador(
                idTenant,
                idAmbiente,
                idUsuario,
                TipoOperacaoAcesso.CriarConta,
                (senha, agora, token) => manutencaoContas.CriarContaAsync(
                    new NovaContaOperador(idUsuario, email, nomeExibicao, codigoPerfil, contaSuporte, RegrasSenhaProvisoria.Vencimento(agora)),
                    senha!,
                    token),
                "Falha ao criar conta.",
                Validar: () => ValidarPerfil(codigoPerfil, contaSuporte),
                LerSenha: provedorSenha.ObterSenhaComConfirmacaoAsync),
            tokenCancelamento);
    }

    private ResultadoAcaoConta? ValidarPerfil(string codigoPerfil, bool contaSuporte)
    {
        if (!catalogoPerfis.Conhece(codigoPerfil))
        {
            return ResultadoAcaoConta.PerfilDesconhecido(codigoPerfil);
        }

        return contaSuporte && !string.Equals(codigoPerfil, CodigosPerfil.Administrador, StringComparison.Ordinal)
            ? ResultadoAcaoConta.SuporteExigeAdministrador()
            : null;
    }
}

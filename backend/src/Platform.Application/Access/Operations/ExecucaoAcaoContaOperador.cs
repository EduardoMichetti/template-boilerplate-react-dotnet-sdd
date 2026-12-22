namespace Platform.Application.Access.Operations;

using Platform.Application.Access.Operations.Ports;
using Platform.Application.Auditing;
using Platform.Domain.Access;

/// <summary>
/// Ação de conta da CLI descrita para <see cref="ExecucaoAcaoContaOperador"/>.
/// </summary>
/// <param name="IdTenant">Tenant alvo.</param>
/// <param name="IdAmbiente">Ambiente alvo.</param>
/// <param name="IdUsuario">Conta alvo (pré-atribuída em <c>conta criar</c>).</param>
/// <param name="Tipo">Tipo registrado no histórico.</param>
/// <param name="Executar">Mutação na transação: recebe a senha lida (ou nulo) e o instante da operação.</param>
/// <param name="MensagemFalha">Diagnóstico quando o adaptador não deu mensagem.</param>
/// <param name="Validar">Regra sem banco, conferida antes de ler a senha; nulo = aceita.</param>
/// <param name="LerSenha">Leitura da senha (prompt ou entrada redirecionada), depois das regras.</param>
public sealed record AcaoContaOperador(
    Guid IdTenant,
    Guid IdAmbiente,
    Guid IdUsuario,
    TipoOperacaoAcesso Tipo,
    Func<string?, DateTimeOffset, CancellationToken, Task<ResultadoAcaoConta>> Executar,
    string MensagemFalha,
    Func<ResultadoAcaoConta?>? Validar = null,
    Func<CancellationToken, Task<string>>? LerSenha = null);

/// <summary>
/// Sequência comum das ações de conta da CLI: autorização do operador, regra sem banco,
/// leitura da senha, mutação e registro de sucesso na mesma transação. Recusa de regra vira <c>Negado</c> e
/// falha vira <c>Falha</c>, ambos registrados em transação separada (o alvo já foi validado ou pré-atribuído).
/// </summary>
/// <param name="verificadorAutorizacao">Autorização do login individual.</param>
/// <param name="registroOperacoes">Histórico append-only.</param>
/// <param name="contextoOperacao">IdOperacao e instante da execução.</param>
/// <param name="classificadorFalha">Classificação de exceções de persistência.</param>
public sealed class ExecucaoAcaoContaOperador(
    IVerificadorAutorizacaoOperador verificadorAutorizacao,
    IRegistroOperacoesAcesso registroOperacoes,
    IContextoOperacao contextoOperacao,
    IClassificadorFalhaPersistencia classificadorFalha)
{
    /// <summary>
    /// Executa a ação.
    /// </summary>
    /// <param name="acao">Ação descrita.</param>
    /// <param name="tokenCancelamento">Token de cancelamento.</param>
    /// <returns>Resultado para a saída JSON.</returns>
    public async Task<ResultadoOperacao> ExecutarAsync(AcaoContaOperador acao, CancellationToken tokenCancelamento = default)
    {
        ArgumentNullException.ThrowIfNull(acao);
        Guid idOperacao = contextoOperacao.IdOperacao;
        DateTimeOffset agora = contextoOperacao.InstanteOperacao;

        ResultadoAutorizacaoOperador autorizacao = (await verificadorAutorizacao.VerificarAutorizacaoAsync(acao.IdTenant, acao.IdAmbiente, tokenCancelamento))
            .RestringirA(acao.Tipo);
        if (!autorizacao.Autorizado)
        {
            return ResultadoOperacao.CriarNegado(
                idOperacao, acao.IdTenant, acao.IdAmbiente, acao.IdUsuario, autorizacao.LoginOperador, acao.Tipo,
                autorizacao.CodigoNegacao ?? "AUTORIZACAO_NEGADA", agora, autorizacao.MensagemDiagnostico ?? "Operador não autorizado.");
        }

        Execucao execucao = new(acao, idOperacao, agora, autorizacao.LoginOperador);
        if (acao.Validar?.Invoke() is { } recusa)
        {
            return await RecusarAsync(execucao, recusa, tokenCancelamento);
        }

        string? senha = acao.LerSenha is null ? null : await acao.LerSenha(tokenCancelamento);

        await using ITransacaoOperacaoAcesso transacao = await registroOperacoes.IniciarTransacaoAsync(tokenCancelamento);
        try
        {
            ResultadoAcaoConta resultado = await acao.Executar(senha, agora, tokenCancelamento);
            if (!resultado.Sucesso)
            {
                await transacao.DesfazerAsync(tokenCancelamento);
                return await RecusarAsync(execucao, resultado, tokenCancelamento);
            }

            await transacao.RegistrarSucessoEConfirmarAsync(
                execucao.Dados(ResultadoOperacaoAcesso.Sucesso, "SUCESSO", resultado.Detalhe), tokenCancelamento);
            return ResultadoOperacao.CriarSucesso(idOperacao, acao.IdTenant, acao.IdAmbiente, acao.IdUsuario, execucao.Login, acao.Tipo, agora);
        }
        catch (Exception ex)
        {
            await transacao.DesfazerAsync(tokenCancelamento);
            FalhaOperacaoClassificada falha = FalhaOperacaoClassificada.De(ex, classificadorFalha);
            await RegistrarSeparadoAsync(execucao.Dados(ResultadoOperacaoAcesso.Falha, falha.Codigo, null), tokenCancelamento);
            return ResultadoOperacao.CriarFalha(
                idOperacao, acao.IdTenant, acao.IdAmbiente, acao.IdUsuario, execucao.Login, acao.Tipo, falha.Codigo, agora, falha.MensagemDiagnostico);
        }
    }

    private async Task<ResultadoOperacao> RecusarAsync(Execucao execucao, ResultadoAcaoConta recusa, CancellationToken tokenCancelamento)
    {
        AcaoContaOperador acao = execucao.Acao;
        string mensagem = recusa.Mensagem ?? acao.MensagemFalha;
        if (recusa.Negacao)
        {
            await RegistrarSeparadoAsync(execucao.Dados(ResultadoOperacaoAcesso.Negado, recusa.Codigo, recusa.Detalhe), tokenCancelamento);
            return ResultadoOperacao.CriarNegado(
                execucao.IdOperacao, acao.IdTenant, acao.IdAmbiente, acao.IdUsuario, execucao.Login, acao.Tipo, recusa.Codigo, execucao.Agora, mensagem);
        }

        await RegistrarSeparadoAsync(execucao.Dados(ResultadoOperacaoAcesso.Falha, recusa.Codigo, recusa.Detalhe), tokenCancelamento);
        return ResultadoOperacao.CriarFalha(
            execucao.IdOperacao, acao.IdTenant, acao.IdAmbiente, acao.IdUsuario, execucao.Login, acao.Tipo, recusa.Codigo, execucao.Agora, mensagem);
    }

    private async Task RegistrarSeparadoAsync(DadosRegistroOperacao dados, CancellationToken tokenCancelamento)
    {
        try
        {
            await registroOperacoes.RegistrarFalhaOuNegadoEmTransacaoSeparadaAsync(dados, tokenCancelamento);
        }
        catch
        {
            // Protegido por journal de processo caso o banco falhe
        }
    }

    private sealed record Execucao(AcaoContaOperador Acao, Guid IdOperacao, DateTimeOffset Agora, string Login)
    {
        public DadosRegistroOperacao Dados(ResultadoOperacaoAcesso resultado, string codigo, DetalheRegistroConta? detalhe) =>
            new(IdOperacao, Acao.IdTenant, Acao.IdAmbiente, Acao.IdUsuario, Login, Acao.Tipo, null, Agora, resultado, codigo, Detalhe: detalhe);
    }
}

namespace Platform.Infrastructure.Persistence.TenantAccess.Entities;

using Platform.Domain.Access;
using Platform.Domain.Time;

/// <summary>
/// Registro histórico append-only de uma operação de acesso. Não herda a base
/// auditável mutável; somente INSERT. Autoria: login PostgreSQL individual (CLI e agendador) ou conta
/// autenticada na interface (<see cref="IdUsuarioAutor"/>). Nunca há senha, hash, ticket ou dado de
/// sessão em coluna nenhuma; nome e e-mail só nas correções, exigidos pela spec.
/// </summary>
public sealed class RegistroOperacaoAcesso
{
    /// <summary>
    /// UUID v7 não vazio, PK do evento e correlação do comando.
    /// </summary>
    public Guid IdOperacao { get; set; }

    /// <summary>
    /// Tenant do alvo validado (referência sem constraint).
    /// </summary>
    public Guid IdTenant { get; set; }

    /// <summary>
    /// Ambiente do alvo validado (referência sem constraint).
    /// </summary>
    public Guid IdAmbiente { get; set; }

    /// <summary>
    /// UUID opcional; referência sem FK à conta alvo, preservada após evolução da conta.
    /// </summary>
    public Guid? IdUsuarioAlvo { get; set; }

    /// <summary>
    /// UUID opcional; referência sem FK à conta autenticada autora (só com <c>PapelExecutor = Usuario</c>).
    /// </summary>
    public Guid? IdUsuarioAutor { get; set; }

    /// <summary>
    /// string de 1 a 128: login PostgreSQL individual autenticado do operador ou do agendador; nulo com
    /// <c>PapelExecutor = Usuario</c>.
    /// </summary>
    public string? LoginOperador { get; set; }

    /// <summary>
    /// Papel do executor: pelo grupo PostgreSQL do login (<c>Agendador</c> só em
    /// <c>LimparSessoes</c>) ou a conta autenticada (<c>Usuario</c>).
    /// </summary>
    public PapelExecutorOperacao PapelExecutor { get; set; }

    /// <summary>
    /// Tipo da operação executada.
    /// </summary>
    public TipoOperacaoAcesso TipoOperacao { get; set; }

    /// <summary>
    /// string opcional até 128: código de permissão quando relevante.
    /// </summary>
    public string? CodigoPermissao { get; set; }

    /// <summary>
    /// Perfil anterior, só em <c>TrocarPerfil</c>.
    /// </summary>
    public string? CodigoPerfilAnterior { get; set; }

    /// <summary>
    /// Perfil atribuído, só em <c>CriarConta</c> e <c>TrocarPerfil</c>.
    /// </summary>
    public string? CodigoPerfilNovo { get; set; }

    /// <summary>
    /// Motivo do bloqueio ou da desativação, só em <c>BloquearConta</c> e <c>DesativarConta</c>; obrigatório
    /// quando a autoria é <c>Usuario</c>.
    /// </summary>
    public MotivoSituacaoConta? MotivoSituacao { get; set; }

    /// <summary>
    /// Nome anterior, só em <c>CorrigirDadosConta</c> e <c>CorrigirProprioNome</c> (dado pessoal).
    /// </summary>
    public string? NomeAnterior { get; set; }

    /// <summary>
    /// Nome novo, só em <c>CorrigirDadosConta</c> e <c>CorrigirProprioNome</c> (dado pessoal).
    /// </summary>
    public string? NomeNovo { get; set; }

    /// <summary>
    /// E-mail anterior, só em <c>CorrigirDadosConta</c> (dado pessoal).
    /// </summary>
    public string? EmailAnterior { get; set; }

    /// <summary>
    /// E-mail novo, só em <c>CorrigirDadosConta</c> (dado pessoal).
    /// </summary>
    public string? EmailNovo { get; set; }

    /// <summary>
    /// Instante UTC do registro, igual ao <c>InstanteOperacao</c> do comando.
    /// </summary>
    public DateTimeOffset RegistradaEm { get; set; }

    /// <summary>
    /// Resultado da operação.
    /// </summary>
    public ResultadoOperacaoAcesso Resultado { get; set; }

    /// <summary>
    /// string até 100, código estável seguro (sem mensagem SQL).
    /// </summary>
    public string CodigoResultado { get; set; } = string.Empty;

    /// <summary>
    /// int 1–365, somente <c>LimparSessoes</c>: retenção aplicada.
    /// </summary>
    public int? RetencaoDias { get; set; }

    /// <summary>
    /// Somente <c>LimparSessoes</c>: <c>RegistradaEm - RetencaoDias</c>.
    /// </summary>
    public DateTimeOffset? InstanteCorte { get; set; }

    /// <summary>
    /// int ≥ 0, somente <c>LimparSessoes</c>; 0 quando nada era elegível ou houve falha.
    /// </summary>
    public int? QuantidadeRemovida { get; set; }

    /// <summary>
    /// Valida as invariantes do registro, inclusive a coerência dos campos de limpeza.
    /// </summary>
    public void Validar()
    {
        if (IdOperacao == Guid.Empty)
        {
            throw new ArgumentException("IdOperacao deve ser um UUID não vazio.", nameof(IdOperacao));
        }

        if (IdTenant == Guid.Empty || IdAmbiente == Guid.Empty)
        {
            throw new ArgumentException("IdTenant e IdAmbiente devem ser UUIDs não vazios.", nameof(IdTenant));
        }

        if (IdUsuarioAlvo == Guid.Empty)
        {
            throw new ArgumentException("IdUsuarioAlvo, quando informado, deve ser não vazio.", nameof(IdUsuarioAlvo));
        }

        if (LoginOperador is not null && (string.IsNullOrWhiteSpace(LoginOperador) || LoginOperador.Length > 128))
        {
            throw new ArgumentException("LoginOperador, quando informado, deve conter entre 1 e 128 caracteres.", nameof(LoginOperador));
        }

        ValidarAutoria();
        ValidarColunasDoTipo();

        if (CodigoPermissao is { Length: 0 or > 128 })
        {
            throw new ArgumentException("CodigoPermissao, quando informado, deve ter até 128 caracteres.", nameof(CodigoPermissao));
        }

        InstanteUtc.Validar(RegistradaEm, nameof(RegistradaEm));

        if (string.IsNullOrWhiteSpace(CodigoResultado) || CodigoResultado.Length > 100)
        {
            throw new ArgumentException("CodigoResultado deve conter entre 1 e 100 caracteres.", nameof(CodigoResultado));
        }

        bool ehLimpeza = TipoOperacao == TipoOperacaoAcesso.LimparSessoes;
        bool camposLimpezaPresentes = RetencaoDias is not null && InstanteCorte is not null && QuantidadeRemovida is not null;
        bool camposLimpezaAusentes = RetencaoDias is null && InstanteCorte is null && QuantidadeRemovida is null;

        if (ehLimpeza)
        {
            if (!camposLimpezaPresentes || IdUsuarioAlvo is not null || CodigoPermissao is not null)
            {
                throw new ArgumentException("LimparSessoes exige retenção, corte e quantidade, sem conta ou permissão alvo.", nameof(TipoOperacao));
            }

            if (RetencaoDias is < 1 or > 365 || QuantidadeRemovida < 0)
            {
                throw new ArgumentException("RetencaoDias deve estar em 1–365 e QuantidadeRemovida ser não negativa.", nameof(RetencaoDias));
            }

            InstanteUtc.Validar(InstanteCorte!.Value, nameof(InstanteCorte));
        }
        else if (!camposLimpezaAusentes)
        {
            throw new ArgumentException("Campos de limpeza só podem ser preenchidos em LimparSessoes.", nameof(TipoOperacao));
        }
    }

    /// <summary>
    /// Mesma regra do CHECK <c>ck_operacoes_acesso_papel_executor</c>: login para CLI e agendador, conta
    /// autora para a interface, nunca os dois.
    /// </summary>
    private void ValidarAutoria()
    {
        bool porLogin = PapelExecutor is PapelExecutorOperacao.Operador or PapelExecutorOperacao.Agendador;
        bool autoriaCoerente = porLogin
            ? LoginOperador is not null && IdUsuarioAutor is null
            : LoginOperador is null && IdUsuarioAutor is { } autor && autor != Guid.Empty;
        if (!Enum.IsDefined(PapelExecutor) || !PapelExecutor.PodeExecutar(TipoOperacao) || !autoriaCoerente)
        {
            throw new ArgumentException(
                "PapelExecutor incoerente: Operador/Agendador exigem login (Agendador só em LimparSessoes); Usuario exige a conta autora, sem login.",
                nameof(PapelExecutor));
        }
    }

    /// <summary>
    /// Mesmas regras dos CHECKs <c>ck_operacoes_acesso_perfil</c>, <c>_motivo</c> e <c>_correcao</c>.
    /// </summary>
    private void ValidarColunasDoTipo()
    {
        bool sucesso = Resultado == ResultadoOperacaoAcesso.Sucesso;
        bool perfilPermitido = TipoOperacao is TipoOperacaoAcesso.CriarConta or TipoOperacaoAcesso.TrocarPerfil;
        bool perfilCoerente = (perfilPermitido || (CodigoPerfilAnterior is null && CodigoPerfilNovo is null))
            && (TipoOperacao != TipoOperacaoAcesso.CriarConta || CodigoPerfilAnterior is null)
            && (TipoOperacao != TipoOperacaoAcesso.TrocarPerfil || !sucesso || (CodigoPerfilAnterior is not null && CodigoPerfilNovo is not null));
        if (!perfilCoerente)
        {
            throw new ArgumentException("Colunas de perfil só em CriarConta (novo) e TrocarPerfil (os dois).", nameof(CodigoPerfilNovo));
        }

        bool situacao = TipoOperacao is TipoOperacaoAcesso.BloquearConta or TipoOperacaoAcesso.DesativarConta;
        bool motivoCoerente = (MotivoSituacao is null || (situacao && Enum.IsDefined(MotivoSituacao.Value)))
            && !(sucesso && situacao && PapelExecutor == PapelExecutorOperacao.Usuario && MotivoSituacao is null);
        if (!motivoCoerente)
        {
            throw new ArgumentException("MotivoSituacao só em BloquearConta/DesativarConta e obrigatório pela interface.", nameof(MotivoSituacao));
        }

        bool paresCompletos = (NomeAnterior is null) == (NomeNovo is null) && (EmailAnterior is null) == (EmailNovo is null);
        bool nomePermitido = NomeNovo is null || TipoOperacao is TipoOperacaoAcesso.CorrigirDadosConta or TipoOperacaoAcesso.CorrigirProprioNome;
        bool emailPermitido = EmailNovo is null || TipoOperacao == TipoOperacaoAcesso.CorrigirDadosConta;
        bool correcaoPreenchida = !sucesso
            || ((TipoOperacao != TipoOperacaoAcesso.CorrigirDadosConta || NomeNovo is not null || EmailNovo is not null)
                && (TipoOperacao != TipoOperacaoAcesso.CorrigirProprioNome || NomeNovo is not null));
        if (!paresCompletos || !nomePermitido || !emailPermitido || !correcaoPreenchida)
        {
            throw new ArgumentException("Nome e e-mail só nas correções, em pares completos.", nameof(NomeNovo));
        }
    }
}

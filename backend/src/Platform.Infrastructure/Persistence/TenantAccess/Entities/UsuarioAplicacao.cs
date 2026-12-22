namespace Platform.Infrastructure.Persistence.TenantAccess.Entities;

using Microsoft.AspNetCore.Identity;
using Platform.Domain.Access;
using Platform.Domain.Auditing;

/// <summary>
/// Conta local da aplicação, exclusiva desta instalação. Mantém <see cref="IdentityUser{TKey}"/>
/// (Email, UserName, PasswordHash, SecurityStamp, ConcurrencyStamp, lockout) e implementa os
/// metadados de auditoria. Propriedades herdadas não são renomeáveis: as colunas são mapeadas
/// para o padrão (<c>Id</c> → <c>IdUsuario</c>). Guarda o perfil
/// (código, não permissões), a preferência de tema, a senha provisória e o estado administrativo.
/// </summary>
public sealed class UsuarioAplicacao : IdentityUser<Guid>, IEntidadeAuditavel
{
    /// <summary>Tamanho máximo do nome de exibição.</summary>
    public const int TamanhoMaximoNome = 120;

    /// <summary>Tamanho máximo do e-mail.</summary>
    public const int TamanhoMaximoEmail = 254;

    /// <summary>
    /// FK para <c>identidade_banco.IdTenant</c>: tenant proprietário desta conta (mesma instalação).
    /// </summary>
    public Guid FkIdTenant { get; set; }

    /// <summary>
    /// Nome de exibição obrigatório (1 a 120 caracteres).
    /// </summary>
    public string NomeExibicao { get; set; } = string.Empty;

    /// <summary>
    /// Conta habilitada; <c>false</c> nega login e próximas operações protegidas. Acompanha
    /// <see cref="DesativadaEm"/> (CHECK <c>ck_usuarios_desativacao</c>): muda só por
    /// <see cref="Desativar"/> e <see cref="Reativar"/>.
    /// </summary>
    public bool EstaAtivo { get; private set; } = true;

    /// <summary>
    /// Código do perfil de acesso, 1–64 no formato de <see cref="CodigosPerfil.PadraoFormato"/>.
    /// Texto, não FK: as permissões vêm do catálogo de perfis a cada operação.
    /// </summary>
    public string CodigoPerfil { get; set; } = CodigosPerfil.Usuario;

    /// <summary>
    /// Preferência de tema da conta.
    /// </summary>
    public PreferenciaTema PreferenciaTema { get; set; } = PreferenciaTema.Sistema;

    /// <summary>
    /// Conta de suporte do mantenedor, marcada só pela CLI na criação; exige perfil Administrador.
    /// </summary>
    public bool ContaSuporte { get; set; }

    /// <summary>
    /// Vira <c>true</c> na primeira troca da senha provisória da criação e nunca volta.
    /// </summary>
    public bool PrimeiroAcessoConcluido { get; set; }

    /// <summary>
    /// Instante UTC em que a senha provisória vence; nulo = senha definitiva.
    /// </summary>
    public DateTimeOffset? SenhaProvisoriaAte { get; set; }

    /// <summary>
    /// Instante UTC do último login bem-sucedido; nunca gravado por requisição comum.
    /// </summary>
    public DateTimeOffset? UltimoAcessoEm { get; set; }

    /// <summary>
    /// Instante UTC do bloqueio administrativo vigente; nulo = sem bloqueio administrativo.
    /// </summary>
    public DateTimeOffset? BloqueadaEm { get; private set; }

    /// <summary>
    /// Motivo do bloqueio administrativo; só com <see cref="BloqueadaEm"/>.
    /// </summary>
    public MotivoSituacaoConta? MotivoBloqueio { get; private set; }

    /// <summary>
    /// Instante UTC da desativação; nulo = conta não desativada.
    /// </summary>
    public DateTimeOffset? DesativadaEm { get; private set; }

    /// <summary>
    /// Motivo da desativação; só com <see cref="DesativadaEm"/> (nulo quando a CLI não informou).
    /// </summary>
    public MotivoSituacaoConta? MotivoDesativacao { get; private set; }

    /// <inheritdoc />
    public DateTimeOffset CriadoEm { get; set; }

    /// <inheritdoc />
    public TipoAutor TipoAutorCriacao { get; set; }

    /// <inheritdoc />
    public string? AutorCriacao { get; set; }

    /// <inheritdoc />
    public Guid IdOperacaoCriacao { get; set; }

    /// <inheritdoc />
    public DateTimeOffset? AlteradoEm { get; set; }

    /// <inheritdoc />
    public TipoAutor? TipoAutorAlteracao { get; set; }

    /// <inheritdoc />
    public string? AutorAlteracao { get; set; }

    /// <inheritdoc />
    public Guid? IdOperacaoAlteracao { get; set; }

    /// <summary>
    /// Desativa a conta: <c>EstaAtivo = false</c>, instante e motivo (opcional na CLI).
    /// </summary>
    /// <param name="instante">Instante da operação.</param>
    /// <param name="motivo">Motivo informado, ou nulo.</param>
    public void Desativar(DateTimeOffset instante, MotivoSituacaoConta? motivo)
    {
        EstaAtivo = false;
        DesativadaEm = instante;
        MotivoDesativacao = motivo;
    }

    /// <summary>
    /// Reativa a conta, sem desfazer o bloqueio administrativo.
    /// </summary>
    public void Reativar()
    {
        EstaAtivo = true;
        DesativadaEm = null;
        MotivoDesativacao = null;
    }

    /// <summary>
    /// Aplica o bloqueio administrativo com motivo.
    /// </summary>
    /// <param name="instante">Instante da operação.</param>
    /// <param name="motivo">Motivo obrigatório.</param>
    public void Bloquear(DateTimeOffset instante, MotivoSituacaoConta motivo)
    {
        BloqueadaEm = instante;
        MotivoBloqueio = motivo;
    }

    /// <summary>
    /// Remove o bloqueio administrativo (o temporário do Identity é zerado por quem desbloqueia).
    /// </summary>
    public void Desbloquear()
    {
        BloqueadaEm = null;
        MotivoBloqueio = null;
    }

    /// <summary>
    /// Valida as invariantes de negócio da conta, as mesmas dos CHECKs (metadados de auditoria são
    /// validados pelo interceptor).
    /// </summary>
    public void Validar()
    {
        if (Id == Guid.Empty)
        {
            throw new ArgumentException("Id deve ser um UUID não vazio.", nameof(Id));
        }

        if (FkIdTenant == Guid.Empty)
        {
            throw new ArgumentException("FkIdTenant deve ser um UUID não vazio.", nameof(FkIdTenant));
        }

        if (string.IsNullOrWhiteSpace(NomeExibicao) || NomeExibicao.Length > TamanhoMaximoNome)
        {
            throw new ArgumentException("NomeExibicao deve conter entre 1 e 120 caracteres.", nameof(NomeExibicao));
        }

        if (string.IsNullOrWhiteSpace(Email) || Email.Length > TamanhoMaximoEmail)
        {
            throw new ArgumentException("Email deve conter entre 1 e 254 caracteres.", nameof(Email));
        }

        ValidarEstado();
    }

    private void ValidarEstado()
    {
        if (!CodigosPerfil.FormatoValido(CodigoPerfil))
        {
            throw new ArgumentException("CodigoPerfil deve ter de 1 a 64 caracteres no formato do catálogo.", nameof(CodigoPerfil));
        }

        if (!Enum.IsDefined(PreferenciaTema))
        {
            throw new ArgumentException("PreferenciaTema fora do enum.", nameof(PreferenciaTema));
        }

        if (EstaAtivo != (DesativadaEm is null) || (MotivoDesativacao is not null && DesativadaEm is null))
        {
            throw new ArgumentException("EstaAtivo deve acompanhar DesativadaEm, e o motivo exige a desativação.", nameof(DesativadaEm));
        }

        if (MotivoBloqueio is not null && BloqueadaEm is null)
        {
            throw new ArgumentException("MotivoBloqueio exige BloqueadaEm.", nameof(MotivoBloqueio));
        }

        if (ContaSuporte && !string.Equals(CodigoPerfil, CodigosPerfil.Administrador, StringComparison.Ordinal))
        {
            throw new ArgumentException("A conta de suporte precisa do perfil administrador.", nameof(ContaSuporte));
        }
    }
}

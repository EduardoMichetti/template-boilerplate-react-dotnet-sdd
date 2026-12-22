namespace Platform.Infrastructure.Persistence.TenantAccess.Configurations;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Domain.Access;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;

/// <summary>
/// Mapeamento do marcador singleton <c>foundation.identidade_banco</c>.
/// </summary>
public sealed class ConfiguracaoIdentidadeBancoTenant : IEntityTypeConfiguration<IdentidadeBancoTenant>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<IdentidadeBancoTenant> construtor)
    {
        construtor.ToTable("identidade_banco", "foundation", tabela =>
        {
            tabela.HasComment("Identidade singleton do banco da instalação, conferida antes de qualquer acesso a contas e sessões.");
            tabela.HasCheckConstraint("ck_identidade_banco_id_unico", $"\"IdUnico\" = {IdentidadeBancoTenant.IdUnicoPadrao}");
        });

        construtor.HasKey(e => e.IdUnico);
        construtor.Property(e => e.IdUnico)
            .ValueGeneratedNever()
            .HasComment("Chave singleton fixa (IdUnicoPadrao = 1).");

        construtor.Property(e => e.IdTenant)
            .IsRequired()
            .HasComment("UUID imutável do tenant dono deste banco; chave alternativa referenciada pelas contas.");

        construtor.Property(e => e.IdAmbiente)
            .IsRequired()
            .HasComment("UUID imutável do ambiente da instalação.");

        construtor.Property(e => e.EpocaAcesso)
            .IsRequired()
            .HasComment("Geração local de sessões; sessões de outra época são rejeitadas.");

        construtor.Property(e => e.InicializadoEm)
            .IsRequired()
            .HasColumnType(MapeamentoAuditoria.TipoInstante)
            .HasComment("Instante UTC da inicialização técnica, do TimeProvider do tooling.");

        construtor.HasAlternateKey(e => e.IdTenant);
    }
}

/// <summary>
/// Mapeamento de <c>access.usuarios</c> (conta Identity local com auditoria; perfil, tema, senha
/// provisória e estado administrativo).
/// </summary>
public sealed class ConfiguracaoUsuarioAplicacao : IEntityTypeConfiguration<UsuarioAplicacao>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<UsuarioAplicacao> construtor)
    {
        construtor.ToTable("usuarios", "access", tabela =>
        {
            tabela.HasComment("Contas locais da aplicação, exclusivas do tenant desta instalação.");
            tabela.HasCheckConstraint("ck_usuarios_nome_exibicao", "char_length(\"NomeExibicao\") BETWEEN 1 AND 120");
            tabela.HasCheckConstraint("ck_usuarios_codigo_perfil", $"\"CodigoPerfil\" ~ '{CodigosPerfil.PadraoFormato}'");
            tabela.HasCheckConstraint("ck_usuarios_preferencia_tema", $"\"PreferenciaTema\" IN ({MapeamentoAuditoria.ValoresEnum<PreferenciaTema>()})");
            tabela.HasCheckConstraint(
                "ck_usuarios_desativacao",
                "\"EstaAtivo\" = (\"DesativadaEm\" IS NULL) AND (\"MotivoDesativacao\" IS NULL OR \"DesativadaEm\" IS NOT NULL)");
            tabela.HasCheckConstraint("ck_usuarios_bloqueio", "\"MotivoBloqueio\" IS NULL OR \"BloqueadaEm\" IS NOT NULL");
            tabela.HasCheckConstraint(
                "ck_usuarios_suporte_administrador",
                $"NOT \"ContaSuporte\" OR \"CodigoPerfil\" = '{CodigosPerfil.Administrador}'");
            tabela.HasCheckConstraint(
                "ck_usuarios_motivo_bloqueio",
                $"\"MotivoBloqueio\" IS NULL OR \"MotivoBloqueio\" IN ({MapeamentoAuditoria.ValoresEnum<MotivoSituacaoConta>()})");
            tabela.HasCheckConstraint(
                "ck_usuarios_motivo_desativacao",
                $"\"MotivoDesativacao\" IS NULL OR \"MotivoDesativacao\" IN ({MapeamentoAuditoria.ValoresEnum<MotivoSituacaoConta>()})");
        });

        construtor.HasKey(u => u.Id);
        construtor.Property(u => u.Id)
            .HasColumnName("IdUsuario")
            .ValueGeneratedNever()
            .HasComment("UUID v7 da conta, gerado pelo servidor.");

        construtor.Property(u => u.FkIdTenant)
            .IsRequired()
            .HasComment("FK para identidade_banco.IdTenant: tenant dono da conta.");

        construtor.Property(u => u.NomeExibicao)
            .IsRequired()
            .HasMaxLength(120)
            .HasComment("Nome de exibição (1 a 120 caracteres); dado pessoal.");

        construtor.Property(u => u.EstaAtivo)
            .IsRequired()
            .HasComment("Conta habilitada; false nega login e operações protegidas. Acompanha DesativadaEm.");

        construtor.Property(u => u.CodigoPerfil)
            .IsRequired()
            .HasMaxLength(CodigosPerfil.TamanhoMaximo)
            .HasComment("Código do perfil de acesso (catálogo em código, não FK); permissões calculadas a cada operação.");

        MapeamentoAuditoria.MapearEnumTexto(construtor.Property(u => u.PreferenciaTema), "Preferência de tema da conta (Sistema, Claro, Escuro).")
            .HasMaxLength(16)
            .IsRequired();

        construtor.Property(u => u.ContaSuporte)
            .IsRequired()
            .HasComment("Conta de suporte do mantenedor, marcada só pela CLI na criação; exige perfil administrador.");

        construtor.Property(u => u.PrimeiroAcessoConcluido)
            .IsRequired()
            .HasComment("Primeira troca da senha provisória da criação concluída; nunca volta a false.");

        construtor.Property(u => u.SenhaProvisoriaAte)
            .HasColumnType(MapeamentoAuditoria.TipoInstante)
            .HasComment("Vencimento UTC da senha provisória; nulo = senha definitiva.");

        construtor.Property(u => u.UltimoAcessoEm)
            .HasColumnType(MapeamentoAuditoria.TipoInstante)
            .HasComment("Instante UTC do último login bem-sucedido; nulo = nunca registrado.");

        construtor.Property(u => u.BloqueadaEm)
            .HasColumnType(MapeamentoAuditoria.TipoInstante)
            .HasComment("Instante UTC do bloqueio administrativo vigente; nulo = sem bloqueio administrativo.");

        MapeamentoAuditoria.MapearEnumTexto(construtor.Property(u => u.MotivoBloqueio), "Motivo do bloqueio administrativo; só com BloqueadaEm.");

        construtor.Property(u => u.DesativadaEm)
            .HasColumnType(MapeamentoAuditoria.TipoInstante)
            .HasComment("Instante UTC da desativação; nulo = conta não desativada.");

        MapeamentoAuditoria.MapearEnumTexto(construtor.Property(u => u.MotivoDesativacao), "Motivo da desativação; só com DesativadaEm (nulo quando a CLI não informou).");

        construtor.Property(u => u.UserName)
            .HasMaxLength(254)
            .HasComment("Nome de usuário Identity, derivado do email.");

        construtor.Property(u => u.NormalizedUserName)
            .HasMaxLength(254)
            .HasComment("Nome de usuário normalizado pelo Identity.");

        construtor.Property(u => u.Email)
            .HasMaxLength(254)
            .HasComment("Email de login (até 254); dado pessoal.");

        construtor.Property(u => u.NormalizedEmail)
            .HasMaxLength(254)
            .HasComment("Email normalizado; único no banco da instalação.");

        construtor.Property(u => u.EmailConfirmed)
            .HasComment("Confirmação de email do Identity; não exigida.");

        construtor.Property(u => u.PasswordHash)
            .HasComment("Hash nativo do Identity; nunca senha pura.");

        construtor.Property(u => u.SecurityStamp)
            .HasComment("Carimbo de segurança vigente; mudança invalida sessões.");

        construtor.Property(u => u.ConcurrencyStamp)
            .HasComment("Token de concorrência da conta, renovado pelo Identity a cada atualização.");

        construtor.Property(u => u.PhoneNumber)
            .HasComment("Telefone do Identity; sem uso.");

        construtor.Property(u => u.PhoneNumberConfirmed)
            .HasComment("Confirmação de telefone do Identity; sem uso.");

        construtor.Property(u => u.TwoFactorEnabled)
            .HasComment("2FA do Identity; sem uso.");

        construtor.Property(u => u.LockoutEnd)
            .HasColumnType(MapeamentoAuditoria.TipoInstante)
            .HasComment("Fim UTC do bloqueio por tentativas, gravado a partir do TimeProvider.");

        construtor.Property(u => u.LockoutEnabled)
            .HasComment("Lockout habilitado em toda conta desde a criação.");

        construtor.Property(u => u.AccessFailedCount)
            .HasComment("Falhas de senha consecutivas desde o último sucesso ou bloqueio.");

        MapeamentoAuditoria.Mapear(construtor, "usuarios");

        construtor.HasIndex(u => u.NormalizedEmail).IsUnique();
        construtor.HasIndex(u => u.FkIdTenant);
        construtor.HasIndex(u => u.CodigoPerfil);
        construtor.HasIndex(u => u.UltimoAcessoEm);
        construtor.HasIndex(u => u.NomeExibicao);

        construtor.HasOne<IdentidadeBancoTenant>()
            .WithMany()
            .HasForeignKey(u => u.FkIdTenant)
            .HasPrincipalKey(t => t.IdTenant)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>
/// Mapeamento das tabelas auxiliares do Identity, mantidas vazias e sem uso
///.
/// </summary>
public static class ConfiguracaoTabelasAuxiliaresIdentity
{
    /// <summary>
    /// Aplica nomes de tabela, colunas e comentários às tabelas auxiliares.
    /// </summary>
    /// <param name="construtor">Construtor do modelo.</param>
    public static void Aplicar(ModelBuilder construtor)
    {
        ArgumentNullException.ThrowIfNull(construtor);

        construtor.Entity<IdentityUserClaim<Guid>>(b =>
        {
            b.ToTable("reivindicacoes_usuario", "access", t => t.HasComment("Tabela auxiliar do Identity (claims); vazia e sem uso."));
            b.Property(e => e.Id).HasColumnName("IdReivindicacaoUsuario").HasComment("PK inteira imposta pelo Identity.");
            b.Property(e => e.UserId).HasColumnName("FkIdUsuario").HasComment("FK para a conta.");
            b.Property(e => e.ClaimType).HasComment("Tipo da claim.");
            b.Property(e => e.ClaimValue).HasComment("Valor da claim.");
        });

        construtor.Entity<IdentityUserLogin<Guid>>(b =>
        {
            b.ToTable("logins_usuario", "access", t => t.HasComment("Tabela auxiliar do Identity (logins externos); vazia e sem uso."));
            b.Property(e => e.LoginProvider).HasComment("Provedor externo (parte da PK).");
            b.Property(e => e.ProviderKey).HasComment("Chave no provedor externo (parte da PK).");
            b.Property(e => e.ProviderDisplayName).HasComment("Nome de exibição do provedor.");
            b.Property(e => e.UserId).HasColumnName("FkIdUsuario").HasComment("FK para a conta.");
        });

        construtor.Entity<IdentityUserToken<Guid>>(b =>
        {
            b.ToTable("tokens_usuario", "access", t => t.HasComment("Tabela auxiliar do Identity (tokens); vazia e sem uso."));
            b.Property(e => e.UserId).HasColumnName("FkIdUsuario").HasComment("FK para a conta (parte da PK).");
            b.Property(e => e.LoginProvider).HasComment("Provedor do token (parte da PK).");
            b.Property(e => e.Name).HasComment("Nome do token (parte da PK).");
            b.Property(e => e.Value).HasComment("Valor do token.");
        });
    }
}

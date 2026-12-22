namespace Platform.Infrastructure.Persistence.TenantAccess.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Domain.Access;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;

/// <summary>
/// Mapeamento de <c>access.operacoes_acesso</c> (histórico append-only).
/// </summary>
public sealed class ConfiguracaoRegistroOperacaoAcesso : IEntityTypeConfiguration<RegistroOperacaoAcesso>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<RegistroOperacaoAcesso> construtor)
    {
        construtor.ToTable("operacoes_acesso", "access", tabela =>
        {
            tabela.HasComment("Histórico append-only das operações de contas e sessões, da CLI, do agendador e da interface.");
            tabela.HasCheckConstraint(
                "ck_operacoes_acesso_tipo_operacao",
                $"\"TipoOperacao\" IN ({MapeamentoAuditoria.ValoresEnum<TipoOperacaoAcesso>()})");
            tabela.HasCheckConstraint(
                "ck_operacoes_acesso_resultado",
                $"\"Resultado\" IN ({MapeamentoAuditoria.ValoresEnum<ResultadoOperacaoAcesso>()})");
            tabela.HasCheckConstraint(
                "ck_operacoes_acesso_limpeza",
                "(\"TipoOperacao\" = 'LimparSessoes' AND \"RetencaoDias\" IS NOT NULL AND \"InstanteCorte\" IS NOT NULL " +
                "AND \"QuantidadeRemovida\" IS NOT NULL AND \"IdUsuarioAlvo\" IS NULL AND \"CodigoPermissao\" IS NULL) OR " +
                "(\"TipoOperacao\" <> 'LimparSessoes' AND \"RetencaoDias\" IS NULL AND \"InstanteCorte\" IS NULL AND \"QuantidadeRemovida\" IS NULL)");
            tabela.HasCheckConstraint(
                "ck_operacoes_acesso_valores_limpeza",
                "(\"RetencaoDias\" IS NULL OR \"RetencaoDias\" BETWEEN 1 AND 365) AND (\"QuantidadeRemovida\" IS NULL OR \"QuantidadeRemovida\" >= 0)");
            tabela.HasCheckConstraint(
                "ck_operacoes_acesso_login_operador",
                "\"LoginOperador\" IS NULL OR char_length(\"LoginOperador\") BETWEEN 1 AND 128");
            tabela.HasCheckConstraint("ck_operacoes_acesso_papel_executor", SqlPapelExecutor);
            tabela.HasCheckConstraint("ck_operacoes_acesso_perfil", SqlPerfil);
            tabela.HasCheckConstraint("ck_operacoes_acesso_motivo", SqlMotivo);
            tabela.HasCheckConstraint("ck_operacoes_acesso_correcao", SqlCorrecao);
        });

        construtor.HasKey(r => r.IdOperacao);
        construtor.Property(r => r.IdOperacao)
            .ValueGeneratedNever()
            .HasComment("UUID v7 do evento e correlação do comando.");

        construtor.Property(r => r.IdTenant)
            .IsRequired()
            .HasComment("Tenant do alvo validado (referência sem constraint).");

        construtor.Property(r => r.IdAmbiente)
            .IsRequired()
            .HasComment("Ambiente do alvo validado (referência sem constraint).");

        construtor.Property(r => r.IdUsuarioAlvo)
            .HasComment("Conta alvo (referência sem FK, preservada após evolução da conta).");

        construtor.Property(r => r.IdUsuarioAutor)
            .HasComment("Conta autenticada autora (referência sem FK), só com PapelExecutor = Usuario.");

        construtor.Property(r => r.LoginOperador)
            .HasMaxLength(128)
            .HasComment("Login PostgreSQL individual autenticado do operador ou do agendador; nulo quando a autoria é Usuario.");

        MapeamentoAuditoria.MapearEnumTexto(
                construtor.Property(r => r.PapelExecutor),
                "Papel do executor: grupo PostgreSQL do login (Operador, Agendador; Agendador só em LimparSessoes) ou conta autenticada (Usuario).")
            .HasMaxLength(16)
            .IsRequired();

        MapeamentoAuditoria.MapearEnumTexto(construtor.Property(r => r.TipoOperacao), "Tipo da operação restrita.")
            .IsRequired();

        construtor.Property(r => r.CodigoPermissao)
            .HasMaxLength(128)
            .HasComment("Código de permissão, quando relevante.");

        construtor.Property(r => r.CodigoPerfilAnterior)
            .HasMaxLength(CodigosPerfil.TamanhoMaximo)
            .HasComment("Perfil anterior, só em TrocarPerfil.");

        construtor.Property(r => r.CodigoPerfilNovo)
            .HasMaxLength(CodigosPerfil.TamanhoMaximo)
            .HasComment("Perfil atribuído, só em CriarConta e TrocarPerfil.");

        MapeamentoAuditoria.MapearEnumTexto(
            construtor.Property(r => r.MotivoSituacao),
            "Motivo do bloqueio ou da desativação, só em BloquearConta e DesativarConta; obrigatório quando a autoria é Usuario.");

        construtor.Property(r => r.NomeAnterior)
            .HasMaxLength(UsuarioAplicacao.TamanhoMaximoNome)
            .HasComment("Nome anterior, só em CorrigirDadosConta e CorrigirProprioNome; dado pessoal.");

        construtor.Property(r => r.NomeNovo)
            .HasMaxLength(UsuarioAplicacao.TamanhoMaximoNome)
            .HasComment("Nome novo, só em CorrigirDadosConta e CorrigirProprioNome; dado pessoal.");

        construtor.Property(r => r.EmailAnterior)
            .HasMaxLength(UsuarioAplicacao.TamanhoMaximoEmail)
            .HasComment("E-mail anterior, só em CorrigirDadosConta; dado pessoal.");

        construtor.Property(r => r.EmailNovo)
            .HasMaxLength(UsuarioAplicacao.TamanhoMaximoEmail)
            .HasComment("E-mail novo, só em CorrigirDadosConta; dado pessoal.");

        construtor.Property(r => r.RegistradaEm)
            .IsRequired()
            .HasColumnType(MapeamentoAuditoria.TipoInstante)
            .HasComment("Instante UTC do registro, igual ao InstanteOperacao do comando.");

        MapeamentoAuditoria.MapearEnumTexto(construtor.Property(r => r.Resultado), "Resultado da operação (Sucesso, Negado, Falha).")
            .IsRequired();

        construtor.Property(r => r.CodigoResultado)
            .IsRequired()
            .HasMaxLength(100)
            .HasComment("Código estável e seguro do resultado, sem mensagem SQL.");

        construtor.Property(r => r.RetencaoDias)
            .HasComment("Somente LimparSessoes: retenção aplicada, em dias (1–365).");

        construtor.Property(r => r.InstanteCorte)
            .HasColumnType(MapeamentoAuditoria.TipoInstante)
            .HasComment("Somente LimparSessoes: RegistradaEm - RetencaoDias.");

        construtor.Property(r => r.QuantidadeRemovida)
            .HasComment("Somente LimparSessoes: sessões removidas (0 quando nada elegível ou falha).");

        construtor.HasIndex(r => new { r.IdUsuarioAlvo, r.RegistradaEm });
        construtor.HasIndex(r => new { r.IdUsuarioAutor, r.RegistradaEm });
        construtor.HasIndex(r => r.RegistradaEm);
    }

    /// <summary>
    /// Autoria coerente com o papel: CLI e agendador por login, interface pela conta autora;
    /// <c>Agendador</c> só em <c>LimparSessoes</c>; <c>Usuario</c> fora das operações de manutenção.
    /// </summary>
    private static string SqlPapelExecutor =>
        $"\"PapelExecutor\" IN ({MapeamentoAuditoria.ValoresEnum<PapelExecutorOperacao>()}) AND (" +
        "(\"PapelExecutor\" = 'Operador' AND \"LoginOperador\" IS NOT NULL AND \"IdUsuarioAutor\" IS NULL) OR " +
        "(\"PapelExecutor\" = 'Agendador' AND \"LoginOperador\" IS NOT NULL AND \"IdUsuarioAutor\" IS NULL AND \"TipoOperacao\" = 'LimparSessoes') OR " +
        "(\"PapelExecutor\" = 'Usuario' AND \"IdUsuarioAutor\" IS NOT NULL AND \"LoginOperador\" IS NULL AND " +
        $"\"TipoOperacao\" NOT IN ({string.Join(", ", RegrasPapelExecutor.ForaDaInterface.Select(t => $"'{t}'"))})))";

    /// <summary>Colunas de perfil só em <c>CriarConta</c> (novo) e <c>TrocarPerfil</c> (os dois, exigidos no sucesso: negado e falha podem não conhecer o perfil).</summary>
    private static string SqlPerfil =>
        "(\"TipoOperacao\" IN ('CriarConta', 'TrocarPerfil') OR (\"CodigoPerfilAnterior\" IS NULL AND \"CodigoPerfilNovo\" IS NULL)) " +
        "AND (\"TipoOperacao\" <> 'CriarConta' OR \"CodigoPerfilAnterior\" IS NULL) " +
        "AND (\"TipoOperacao\" <> 'TrocarPerfil' OR \"Resultado\" <> 'Sucesso' OR (\"CodigoPerfilAnterior\" IS NOT NULL AND \"CodigoPerfilNovo\" IS NOT NULL))";

    /// <summary>Motivo só em bloqueio e desativação, do enum, e obrigatório no sucesso quando a autoria é a interface.</summary>
    private static string SqlMotivo =>
        "(\"MotivoSituacao\" IS NULL OR (\"TipoOperacao\" IN ('BloquearConta', 'DesativarConta') " +
        $"AND \"MotivoSituacao\" IN ({MapeamentoAuditoria.ValoresEnum<MotivoSituacaoConta>()}))) " +
        "AND NOT (\"Resultado\" = 'Sucesso' AND \"PapelExecutor\" = 'Usuario' AND \"TipoOperacao\" IN ('BloquearConta', 'DesativarConta') AND \"MotivoSituacao\" IS NULL)";

    /// <summary>Nome e e-mail só nas correções, em pares completos; cada correção bem-sucedida grava o que corrigiu.</summary>
    private static string SqlCorrecao =>
        "((\"NomeAnterior\" IS NULL) = (\"NomeNovo\" IS NULL)) AND ((\"EmailAnterior\" IS NULL) = (\"EmailNovo\" IS NULL)) " +
        "AND (\"NomeNovo\" IS NULL OR \"TipoOperacao\" IN ('CorrigirDadosConta', 'CorrigirProprioNome')) " +
        "AND (\"EmailNovo\" IS NULL OR \"TipoOperacao\" = 'CorrigirDadosConta') " +
        "AND (\"TipoOperacao\" <> 'CorrigirDadosConta' OR \"Resultado\" <> 'Sucesso' OR \"NomeNovo\" IS NOT NULL OR \"EmailNovo\" IS NOT NULL) " +
        "AND (\"TipoOperacao\" <> 'CorrigirProprioNome' OR \"Resultado\" <> 'Sucesso' OR \"NomeNovo\" IS NOT NULL)";
}

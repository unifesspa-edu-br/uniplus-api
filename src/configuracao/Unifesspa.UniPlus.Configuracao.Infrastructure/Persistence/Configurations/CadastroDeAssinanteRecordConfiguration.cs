namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// Tabela <c>configuracao.cadastros_de_assinantes</c>: quem pode assinar documentos pela unidade (ADR-0193). A unidade é
/// guardada por valor, sem chave estrangeira (ADR-0170). Os dados pessoais ficam cifrados (ADR-0121).
/// </summary>
internal sealed class CadastroDeAssinanteRecordConfiguration : IEntityTypeConfiguration<CadastroDeAssinanteRecord>
{
    internal const string IndiceUnicoDoCpf = RestricoesDoBanco.CadastroDeAssinantesCpfAtivos;
    internal const string IndiceUnicoDaReferenciaDoConvite = RestricoesDoBanco.CadastroDeAssinantesReferenciaDoConvite;
    internal const string IndiceUnicoDaConta = RestricoesDoBanco.CadastroDeAssinantesConta;
    internal const string IndiceDaUnidade = "ix_cadastros_de_assinantes_unidade_id";
    internal const string CheckDaConta = "ck_cadastros_de_assinantes_conta_completa";
    internal const string CheckDoPrimeiroAceite = "ck_cadastros_de_assinantes_primeiro_aceite_com_conta";
    internal const string CheckDoUltimoAceite = "ck_cadastros_de_assinantes_ultimo_aceite_com_primeiro";
    internal const string CheckDaRevisaoConfirmada = "ck_cadastros_de_assinantes_revisao_confirmada";
    internal const string CheckDaSituacao = "ck_cadastros_de_assinantes_situacao";
    internal const string CheckDaRemocao = "ck_cadastros_de_assinantes_remocao_sem_aceite";

    private const int NomeMaxLength = 200;
    private const int ContaMaxLength = 255;
    private const int AuditUserMaxLength = 255;

    public void Configure(EntityTypeBuilder<CadastroDeAssinanteRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("cadastros_de_assinantes", ConfigurarChecks);
        builder.HasKey(c => c.Id);

        MapearIdentidadeEContatos(builder);
        MapearUnidadeEConvite(builder);
        MapearAceite(builder);
        MapearConcorrenciaEAuditoria(builder);
        MapearIndices(builder);
    }

    private static void MapearIdentidadeEContatos(EntityTypeBuilder<CadastroDeAssinanteRecord> builder)
    {
        builder.Property(c => c.Nome).HasMaxLength(NomeMaxLength).IsRequired();
        builder.Property(c => c.CpfCifrado).ClassificaComo(ClassificacaoDeProtecao.Identificador).HasColumnType("bytea").IsRequired();
        builder.Property(c => c.CpfIndiceCego).ClassificaComo(ClassificacaoDeProtecao.Identificador).HasColumnType("bytea").IsRequired();
        builder.Property(c => c.EmailCifrado).HasColumnType("bytea").IsRequired();
        builder.Property(c => c.TelefoneCifrado).HasColumnType("bytea").IsRequired();
    }

    private static void MapearUnidadeEConvite(EntityTypeBuilder<CadastroDeAssinanteRecord> builder)
    {
        builder.Property(c => c.UnidadeId).IsRequired();
        builder.Property(c => c.Situacao).IsRequired();
        builder.Property(c => c.ReferenciaDoConvite).IsRequired();
    }

    private static void MapearAceite(EntityTypeBuilder<CadastroDeAssinanteRecord> builder)
    {
        builder.Property(c => c.RevisaoDoAceite).IsRequired();
        builder.Property(c => c.RevisaoConfirmada).IsRequired();
        builder.Property(c => c.PrimeiroAceiteEm);
        builder.Property(c => c.UltimoAceiteEm);
        builder.Property(c => c.ContaEmissor).HasMaxLength(ContaMaxLength);
        builder.Property(c => c.ContaCodigo).HasMaxLength(ContaMaxLength);
    }

    private static void MapearConcorrenciaEAuditoria(EntityTypeBuilder<CadastroDeAssinanteRecord> builder)
    {
        builder.Property(c => c.AvisoDeAceiteId);
        builder.Property(c => c.VersaoDoCadastro).IsRequired();
        builder.Property<uint>("Version").IsRowVersion();
        builder.Property(c => c.CreatedBy).HasMaxLength(AuditUserMaxLength);
        builder.Property(c => c.UpdatedBy).HasMaxLength(AuditUserMaxLength);
    }

    private static void MapearIndices(EntityTypeBuilder<CadastroDeAssinanteRecord> builder)
    {
        builder.HasIndex(c => c.CpfIndiceCego).IsUnique().HasFilter("is_deleted = false").HasDatabaseName(IndiceUnicoDoCpf);
        builder.HasIndex(c => c.ReferenciaDoConvite).IsUnique().HasDatabaseName(IndiceUnicoDaReferenciaDoConvite);
        builder.HasIndex(c => new { c.ContaEmissor, c.ContaCodigo })
            .IsUnique()
            .HasFilter("conta_codigo IS NOT NULL")
            .HasDatabaseName(IndiceUnicoDaConta);
        builder.HasIndex(c => c.UnidadeId).HasDatabaseName(IndiceDaUnidade);
    }

    private static void ConfigurarChecks(TableBuilder<CadastroDeAssinanteRecord> table)
    {
        table.HasComment("Pessoas cadastradas pela gestão de uma unidade para assinar documentos, com aceite do papel.");
        table.HasCheckConstraint(CheckDaConta, "(conta_emissor IS NULL) = (conta_codigo IS NULL)");
        table.HasCheckConstraint(CheckDoPrimeiroAceite, "primeiro_aceite_em IS NULL OR conta_codigo IS NOT NULL");
        table.HasCheckConstraint(CheckDoUltimoAceite, "ultimo_aceite_em IS NULL OR primeiro_aceite_em IS NOT NULL");
        table.HasCheckConstraint(
            CheckDaRevisaoConfirmada,
            "revisao_confirmada >= 0 AND revisao_confirmada <= revisao_do_aceite AND (revisao_confirmada = 0 OR primeiro_aceite_em IS NOT NULL)");
        table.HasCheckConstraint(CheckDaSituacao, "situacao IN (1, 2)");
        table.HasCheckConstraint(CheckDaRemocao, "is_deleted = false OR primeiro_aceite_em IS NULL");
    }
}

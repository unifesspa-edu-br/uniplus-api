namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class EncaminhamentoDaConvocacaoConfiguration : IEntityTypeConfiguration<EncaminhamentoDaConvocacao>
{
    public void Configure(EntityTypeBuilder<EncaminhamentoDaConvocacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarProcessoEBanca(builder);
        ConfigurarConvocacao(builder);
        ConfigurarVinculos(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<EncaminhamentoDaConvocacao> builder)
    {
        builder.ToTable("encaminhamentos_da_convocacao", static tabela =>
        {
            tabela.HasComment("Banca a que cada convocação foi, e quando.");
            tabela.HasCheckConstraint("ck_encaminhamentos_da_convocacao_modalidade",
                $"modalidade_de_origem_codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");
            tabela.HasCheckConstraint("ck_encaminhamentos_da_convocacao_numero_da_chamada", "numero_da_chamada >= 1");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador do encaminhamento.");
    }

    private static void ConfigurarProcessoEBanca(EntityTypeBuilder<EncaminhamentoDaConvocacao> builder)
    {
        builder.Property(e => e.ProcessoSeletivoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Processo seletivo da chamada.");
        builder.Property(e => e.VersaoConfiguracaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Versão da configuração que a chamada segue e que definiu a banca.");
        // É chave estrangeira e fica sem cifra, para o banco garantir que a banca é do processo.
        builder.Property(e => e.BancaId).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Banca que recebeu a convocação.");
        builder.Property(e => e.PrimeiraBancaDaAnaliseId).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Primeira banca declarada no edital para esta análise. Identifica a análise: cada convocação vai a uma só banca dela.");
    }

    private static void ConfigurarConvocacao(EntityTypeBuilder<EncaminhamentoDaConvocacao> builder)
    {
        builder.Property(e => e.ChamadaId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Chamada do Ingresso, sem chave estrangeira.");
        builder.Property(e => e.NumeroDaChamada).HasConversion<NumeroDaChamadaValueConverter>().IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Número da chamada, copiado do Ingresso no encaminhamento.");
        builder.Property(e => e.ConvocacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Convocação do Ingresso, sem chave estrangeira.");
        builder.Property(e => e.InscricaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Inscrição convocada.");
        builder.Property(e => e.ModalidadeDeOrigemCodigo).HasMaxLength(ModalidadeDaConvocacaoCopiada.ComprimentoMaximoDoCodigo).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Código da modalidade em que a pessoa foi convocada.");
        builder.Property(e => e.EncaminhadaEm).HasComment("Instante em que a convocação foi à banca.");
        builder.Property(e => e.EncaminhadaPor).HasMaxLength(255).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasComment("Conta de quem indicou a banca. Vazia quando o sistema a escolheu.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<EncaminhamentoDaConvocacao> builder)
    {
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(e => new { e.VersaoConfiguracaoId, e.ProcessoSeletivoId })
            .HasPrincipalKey(v => new { v.Id, v.ProcessoSeletivoId })
            .HasConstraintName("fk_encaminhamentos_da_convocacao_versao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(e => new { e.BancaId, e.ProcessoSeletivoId })
            .HasPrincipalKey(b => new { b.Id, b.ProcessoSeletivoId })
            .HasConstraintName("fk_encaminhamentos_da_convocacao_banca").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(e => new { BancaId = e.PrimeiraBancaDaAnaliseId, e.ProcessoSeletivoId })
            .HasPrincipalKey(b => new { b.Id, b.ProcessoSeletivoId })
            .HasConstraintName("fk_encaminhamentos_da_convocacao_primeira_banca").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(e => e.InscricaoId)
            .HasConstraintName("fk_encaminhamentos_da_convocacao_inscricao").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<EncaminhamentoDaConvocacao> builder)
    {
        builder.HasIndex(e => new { e.ConvocacaoId, e.PrimeiraBancaDaAnaliseId }).IsUnique()
            .HasDatabaseName("ux_encaminhamentos_da_convocacao_convocacao_analise");
        builder.HasIndex(e => new { e.VersaoConfiguracaoId, e.ProcessoSeletivoId })
            .HasDatabaseName("ix_encaminhamentos_da_convocacao_versao_processo");
        builder.HasIndex(e => new { e.BancaId, e.ProcessoSeletivoId })
            .HasDatabaseName("ix_encaminhamentos_da_convocacao_banca_processo");
        builder.HasIndex(e => new { e.PrimeiraBancaDaAnaliseId, e.ProcessoSeletivoId })
            .HasDatabaseName("ix_encaminhamentos_da_convocacao_primeira_banca_processo");
        builder.HasIndex(e => e.InscricaoId).HasDatabaseName("ix_encaminhamentos_da_convocacao_inscricao");
    }
}

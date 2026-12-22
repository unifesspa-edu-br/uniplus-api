namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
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
            tabela.HasComment("Bancas a que cada convocação foi, na publicação da chamada.");
            tabela.HasCheckConstraint("ck_encaminhamentos_da_convocacao_modalidade",
                $"modalidade_de_origem_codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");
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
        // A banca de heteroidentificação revela a autodeclaração da pessoa, e a biopsicossocial, a deficiência. Fica sem cifra
        // porque é chave estrangeira: cifrada, o banco não garantiria que a banca é do processo.
        builder.Property(e => e.BancaId).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Banca que recebeu a convocação.");
    }

    private static void ConfigurarConvocacao(EntityTypeBuilder<EncaminhamentoDaConvocacao> builder)
    {
        builder.Property(e => e.ChamadaId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Chamada do Ingresso, sem chave estrangeira.");
        builder.Property(e => e.ConvocacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Convocação do Ingresso, sem chave estrangeira.");
        builder.Property(e => e.InscricaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Inscrição convocada.");
        builder.Property(e => e.ModalidadeDeOrigemCodigo).HasMaxLength(ModalidadeDaConvocacaoCopiada.ComprimentoMaximoDoCodigo).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Código da modalidade em que a pessoa foi convocada.");
        builder.Property(e => e.Posicao).HasComment("Posição na lista da modalidade, que pode se repetir entre cursos.");
        builder.Property(e => e.EncaminhadaEm).HasComment("Instante em que a convocação foi à banca.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<EncaminhamentoDaConvocacao> builder)
    {
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(e => new { e.VersaoConfiguracaoId, e.ProcessoSeletivoId })
            .HasPrincipalKey(v => new { v.Id, v.ProcessoSeletivoId })
            .HasConstraintName("fk_encaminhamentos_da_convocacao_versao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(e => new { e.BancaId, e.ProcessoSeletivoId })
            .HasPrincipalKey(b => new { b.Id, b.ProcessoSeletivoId })
            .HasConstraintName("fk_encaminhamentos_da_convocacao_banca").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(e => e.InscricaoId)
            .HasConstraintName("fk_encaminhamentos_da_convocacao_inscricao").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<EncaminhamentoDaConvocacao> builder)
    {
        builder.HasIndex(e => new { e.ConvocacaoId, e.BancaId }).IsUnique()
            .HasDatabaseName("ux_encaminhamentos_da_convocacao_convocacao_banca");
        builder.HasIndex(e => new { e.VersaoConfiguracaoId, e.ProcessoSeletivoId })
            .HasDatabaseName("ix_encaminhamentos_da_convocacao_versao_processo");
        builder.HasIndex(e => new { e.BancaId, e.ProcessoSeletivoId })
            .HasDatabaseName("ix_encaminhamentos_da_convocacao_banca_processo");
        builder.HasIndex(e => e.InscricaoId).HasDatabaseName("ix_encaminhamentos_da_convocacao_inscricao");
    }
}

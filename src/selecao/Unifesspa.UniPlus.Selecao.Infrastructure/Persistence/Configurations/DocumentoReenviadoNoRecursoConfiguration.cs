namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class DocumentoReenviadoNoRecursoConfiguration : IEntityTypeConfiguration<DocumentoReenviadoNoRecurso>
{
    public void Configure(EntityTypeBuilder<DocumentoReenviadoNoRecurso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("documentos_reenviados_recurso", static tabela => tabela.HasComment(
            "Os arquivos de cada versão do recurso que reenviam documento não aceito, com a banca que os reexamina. Só recebe inclusão."));
        builder.HasKey(d => d.Id);
        ConfigurarColunas(builder);
        ConfigurarReferencias(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<DocumentoReenviadoNoRecurso> builder)
    {
        builder.Property(d => d.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador do documento reenviado.");
        builder.Property(d => d.VersaoDoRecursoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Versão do recurso que traz o arquivo.");
        builder.Property(d => d.ArquivoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Arquivo reenviado.");
        builder.Property(d => d.ItemDoParecerId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Item do parecer publicado que não aceitou o documento.");
        builder.Property(d => d.BancaId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Banca que reexamina o documento.");
        builder.Property(d => d.ExigenciaId).ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("Exigência de documento reenviada.");
        builder.Property(d => d.OcorrenciaId).HasComment("Pessoa da família de quem é o documento; vazia quando é da própria pessoa.");
    }

    private static void ConfigurarReferencias(EntityTypeBuilder<DocumentoReenviadoNoRecurso> builder)
    {
        builder.HasOne<VersaoDoRecurso>().WithMany().HasForeignKey(d => d.VersaoDoRecursoId)
            .HasConstraintName("fk_documentos_reenviados_recurso_versao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ArquivoDaApresentacao>().WithMany().HasForeignKey(d => d.ArquivoId)
            .HasConstraintName("fk_documentos_reenviados_recurso_arquivo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ItemDoParecer>().WithMany().HasForeignKey(d => d.ItemDoParecerId)
            .HasConstraintName("fk_documentos_reenviados_recurso_item").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(d => d.BancaId)
            .HasConstraintName("fk_documentos_reenviados_recurso_banca").OnDelete(DeleteBehavior.Restrict);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<DocumentoReenviadoNoRecurso> builder)
    {
        builder.HasIndex(d => new { d.VersaoDoRecursoId, d.ArquivoId, d.BancaId }).IsUnique()
            .HasDatabaseName("ux_documentos_reenviados_recurso_versao_arquivo");
        builder.HasIndex(d => d.ArquivoId).HasDatabaseName("ix_documentos_reenviados_recurso_arquivo");
        builder.HasIndex(d => d.ItemDoParecerId).HasDatabaseName("ix_documentos_reenviados_recurso_item");
        builder.HasIndex(d => new { d.BancaId, d.VersaoDoRecursoId }).HasDatabaseName("ix_documentos_reenviados_recurso_banca");
    }
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DocumentoDaPreAnaliseConfiguration : IEntityTypeConfiguration<DocumentoDaPreAnalise>
{
    public void Configure(EntityTypeBuilder<DocumentoDaPreAnalise> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarDocumento(builder);
        ConfigurarConteudo(builder);
        ConfigurarVinculos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<DocumentoDaPreAnalise> builder)
    {
        builder.ToTable("documentos_da_pre_analise", static tabela =>
        {
            tabela.HasComment("Documentos que quem concluiu cada pré-análise podia abrir. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_documentos_da_pre_analise_cifra", RestricaoDoTextoCifrado.NaoVazio("conteudo_cifrado"));
        });
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador do registro.");
    }

    private static void ConfigurarDocumento(EntityTypeBuilder<DocumentoDaPreAnalise> builder)
    {
        builder.Property(d => d.ExigenciaId).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Exigência do documento, da versão da configuração que o encaminhamento segue, sem chave estrangeira.");
        builder.Property(d => d.OcorrenciaId)
            .HasComment("Referência da pessoa da família no formulário, vazia quando a exigência é da própria pessoa candidata.");
        builder.HasIndex(d => new { d.ConclusaoId, d.ExigenciaId, d.OcorrenciaId }).IsUnique().AreNullsDistinct(false)
            .HasDatabaseName("ux_documentos_da_pre_analise_exigencia_ocorrencia");
    }

    private static void ConfigurarConteudo(EntityTypeBuilder<DocumentoDaPreAnalise> builder) =>
        builder.Property(d => d.Conteudo).HasColumnName("conteudo_cifrado").HasColumnType("bytea").IsRequired()
            .HasConversion(conteudo => conteudo.ParaBytes(), bytes => ConteudoCifradoDoParecer.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Quantidade e SHA-256 do conjunto de arquivos lidos, guardados cifrados.");

    private static void ConfigurarVinculos(EntityTypeBuilder<DocumentoDaPreAnalise> builder)
    {
        builder.Property(d => d.ConclusaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Conclusão a que o registro pertence.");
        builder.HasOne<ConclusaoDaPreAnalise>().WithMany(c => c.Documentos).HasForeignKey(d => d.ConclusaoId)
            .HasConstraintName("fk_documentos_da_pre_analise_conclusao").OnDelete(DeleteBehavior.Restrict);
        builder.Property(d => d.ComprovanteId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Comprovante do envio de onde o documento veio.");
        builder.HasOne<ComprovanteInscricao>().WithMany().HasForeignKey(d => d.ComprovanteId)
            .HasConstraintName("fk_documentos_da_pre_analise_comprovante").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => d.ComprovanteId).HasDatabaseName("ix_documentos_da_pre_analise_comprovante");
    }
}

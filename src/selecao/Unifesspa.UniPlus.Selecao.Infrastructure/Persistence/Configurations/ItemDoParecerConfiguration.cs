namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ItemDoParecerConfiguration : IEntityTypeConfiguration<ItemDoParecer>
{
    public void Configure(EntityTypeBuilder<ItemDoParecer> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarDocumento(builder);
        ConfigurarConteudo(builder);
        ConfigurarVinculos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ItemDoParecer> builder)
    {
        builder.ToTable("itens_do_parecer", static tabela =>
        {
            tabela.HasComment("Decisão de cada parecer sobre cada documento do cadastro. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_itens_do_parecer_cifra", RestricaoDoTextoCifrado.TamanhoDoParecer("conteudo_cifrado"));
        });
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador da decisão sobre o documento.");
    }

    private static void ConfigurarDocumento(EntityTypeBuilder<ItemDoParecer> builder)
    {
        builder.Property(i => i.ExigenciaId).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Exigência de documento decidida, da versão da configuração que o encaminhamento segue, sem chave estrangeira.");
        builder.Property(i => i.OcorrenciaId)
            .HasComment("Referência da pessoa da família no formulário, vazia quando a exigência é da própria pessoa candidata.");
        builder.HasIndex(i => new { i.ParecerId, i.ExigenciaId, i.OcorrenciaId }).IsUnique().AreNullsDistinct(false)
            .HasDatabaseName("ux_itens_do_parecer_exigencia_ocorrencia");
    }

    private static void ConfigurarConteudo(EntityTypeBuilder<ItemDoParecer> builder) =>
        builder.Property(i => i.Conteudo).HasColumnName("conteudo_cifrado").HasColumnType("bytea").IsRequired()
            .HasConversion(conteudo => conteudo.ParaBytes(), bytes => ConteudoCifradoDoParecer.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Resultado, motivo, itens do edital, texto, datas de emissão e de vencimento do documento e quantidade e SHA-256 do conjunto de arquivos analisados, guardados cifrados.");

    private static void ConfigurarVinculos(EntityTypeBuilder<ItemDoParecer> builder)
    {
        builder.Property(i => i.ParecerId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Parecer a que a decisão pertence.");
        builder.HasOne<ParecerDaBanca>().WithMany(p => p.Itens).HasForeignKey(i => i.ParecerId)
            .HasConstraintName("fk_itens_do_parecer_parecer").OnDelete(DeleteBehavior.Restrict);
        builder.Property(i => i.ComprovanteId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Comprovante do envio que foi analisado.");
        builder.HasOne<ComprovanteInscricao>().WithMany().HasForeignKey(i => i.ComprovanteId)
            .HasConstraintName("fk_itens_do_parecer_comprovante").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => i.ComprovanteId).HasDatabaseName("ix_itens_do_parecer_comprovante");
    }
}

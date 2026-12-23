namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class RascunhoDaConferenciaConfiguration : IEntityTypeConfiguration<RascunhoDaConferencia>
{
    public void Configure(EntityTypeBuilder<RascunhoDaConferencia> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarAtribuicao(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<RascunhoDaConferencia> builder)
    {
        builder.ToTable("rascunhos_da_conferencia", static tabela =>
        {
            tabela.HasComment("Marcações salvas por quem está com um cadastro antes do registro final, que as apaga.");
            tabela.HasCheckConstraint("ck_rascunhos_da_conferencia_cifra",
                RestricaoDoTextoCifrado.TamanhoDaConferencia("conteudo_cifrado"));
        });
        builder.HasKey(r => r.Id);
        // Concorrência otimista pela coluna de sistema xmin (ADR-0119).
        builder.Property<uint>("Version").IsRowVersion();
    }

    private static void ConfigurarColunas(EntityTypeBuilder<RascunhoDaConferencia> builder)
    {
        builder.Property(r => r.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador do rascunho.");
        builder.Property(r => r.AvaliacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Avaliação a que o rascunho pertence.");
        builder.Property(r => r.AtribuicaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Atribuição pela qual quem marcou tinha o cadastro.");
        builder.Property(r => r.Conteudo).HasColumnName("conteudo_cifrado").HasColumnType("bytea").IsRequired()
            .HasConversion(conteudo => conteudo.ParaBytes(), bytes => ConteudoCifradoDaConferencia.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Chave, resposta, instante e envio de cada item marcado, guardados cifrados.");
        builder.Property(r => r.GravadoEm).HasComment("Instante da última gravação.");
    }

    // A chave composta impede o rascunho de uma atribuição de outra avaliação; o índice único garante um por atribuição.
    private static void ConfigurarAtribuicao(EntityTypeBuilder<RascunhoDaConferencia> builder)
    {
        builder.HasOne<AtribuicaoDaAvaliacao>().WithMany().HasForeignKey(r => new { r.AtribuicaoId, r.AvaliacaoId })
            .HasPrincipalKey(a => new { a.Id, a.AvaliacaoId })
            .HasConstraintName("fk_rascunhos_da_conferencia_atribuicao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.AtribuicaoId, r.AvaliacaoId }).IsUnique().HasDatabaseName("ux_rascunhos_da_conferencia_atribuicao");
        builder.HasIndex(r => r.AvaliacaoId).HasDatabaseName("ix_rascunhos_da_conferencia_avaliacao");
    }
}

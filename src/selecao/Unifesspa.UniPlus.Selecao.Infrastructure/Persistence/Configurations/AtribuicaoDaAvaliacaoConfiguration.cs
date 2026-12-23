namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AtribuicaoDaAvaliacaoConfiguration : IEntityTypeConfiguration<AtribuicaoDaAvaliacao>
{
    public void Configure(EntityTypeBuilder<AtribuicaoDaAvaliacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarIdentificadores(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculos(builder);
        ConfigurarSucessao(builder);
        ConfigurarIndicesDeApoio(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<AtribuicaoDaAvaliacao> builder)
    {
        builder.ToTable("atribuicoes_da_avaliacao", static tabela =>
        {
            tabela.HasComment("Pessoas designadas que receberam cada avaliação, na ordem em que a receberam. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_atribuicoes_da_avaliacao_anterior", "atribuicao_anterior_id <> id");
            tabela.HasCheckConstraint("ck_atribuicoes_da_avaliacao_cifra", RestricaoDoTextoCifrado.Tamanho("justificativa_cifrada"));
            tabela.HasCheckConstraint("ck_atribuicoes_da_avaliacao_justificativa",
                "atribuicao_anterior_id IS NULL OR justificativa_cifrada IS NOT NULL");
        });
        builder.HasKey(a => a.Id);
    }

    private static void ConfigurarIdentificadores(EntityTypeBuilder<AtribuicaoDaAvaliacao> builder)
    {
        builder.Property(a => a.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador da atribuição.");
        builder.Property(a => a.AvaliacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Avaliação atribuída.");
        builder.Property(a => a.DesignacaoId).HasComment("Designação de quem recebeu o cadastro.");
        builder.Property(a => a.AtribuicaoAnteriorId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Atribuição da mesma avaliação que esta sucede, vazia na primeira.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<AtribuicaoDaAvaliacao> builder)
    {
        builder.Property(a => a.AtribuidaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Emissor da conta de quem atribuiu ou assumiu.");
        builder.Property(a => a.AtribuidaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Conta de quem atribuiu ou assumiu.");
        builder.Property(a => a.AtribuidaEm).HasComment("Instante em que o cadastro foi atribuído ou assumido.");
        builder.Property(a => a.Justificativa).HasColumnName("justificativa_cifrada").HasColumnType("bytea")
            .HasConversion(texto => texto!.ParaBytes(), bytes => TextoSensivelCifrado.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Identificador)
            .HasComment("Justificativa de quem atribuiu, guardada cifrada, vazia quando a própria pessoa assumiu o cadastro.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<AtribuicaoDaAvaliacao> builder)
    {
        builder.HasOne<AvaliacaoDaConvocacao>().WithMany().HasForeignKey(a => a.AvaliacaoId)
            .HasConstraintName("fk_atribuicoes_da_avaliacao_avaliacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(a => a.DesignacaoId)
            .HasConstraintName("fk_atribuicoes_da_avaliacao_designacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasAlternateKey(a => new { a.Id, a.AvaliacaoId, a.DesignacaoId })
            .HasName("uq_atribuicoes_da_avaliacao_avaliacao_designacao");
    }

    private static void ConfigurarSucessao(EntityTypeBuilder<AtribuicaoDaAvaliacao> builder)
    {
        builder.HasAlternateKey(a => new { a.Id, a.AvaliacaoId }).HasName("uq_atribuicoes_da_avaliacao_avaliacao");
        builder.HasOne<AtribuicaoDaAvaliacao>().WithMany().HasForeignKey(a => new { a.AtribuicaoAnteriorId, a.AvaliacaoId })
            .HasPrincipalKey(a => new { a.Id, a.AvaliacaoId })
            .HasConstraintName("fk_atribuicoes_da_avaliacao_anterior").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.AvaliacaoId, "PrimeiraAtribuicao").IsUnique().HasFilter("atribuicao_anterior_id IS NULL")
            .HasDatabaseName("ux_atribuicoes_da_avaliacao_primeira");
        builder.HasIndex(a => new { a.AtribuicaoAnteriorId, a.AvaliacaoId }).IsUnique().HasFilter("atribuicao_anterior_id IS NOT NULL")
            .HasDatabaseName("ux_atribuicoes_da_avaliacao_anterior");
    }

    private static void ConfigurarIndicesDeApoio(EntityTypeBuilder<AtribuicaoDaAvaliacao> builder)
    {
        builder.HasIndex(a => a.AvaliacaoId, "AtribuicoesDaAvaliacao").HasDatabaseName("ix_atribuicoes_da_avaliacao_avaliacao");
        builder.HasIndex(a => a.DesignacaoId).HasDatabaseName("ix_atribuicoes_da_avaliacao_designacao");
    }
}

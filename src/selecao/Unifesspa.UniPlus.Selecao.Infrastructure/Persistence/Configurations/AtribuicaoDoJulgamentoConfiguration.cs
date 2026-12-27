namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class AtribuicaoDoJulgamentoConfiguration : IEntityTypeConfiguration<AtribuicaoDoJulgamento>
{
    public void Configure(EntityTypeBuilder<AtribuicaoDoJulgamento> builder)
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

    private static void ConfigurarTabela(EntityTypeBuilder<AtribuicaoDoJulgamento> builder)
    {
        builder.ToTable("atribuicoes_do_julgamento", static tabela =>
        {
            tabela.HasComment("Pessoas designadas que receberam cada julgamento de recurso, na ordem em que o receberam. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_atribuicoes_do_julgamento_anterior", "atribuicao_anterior_id <> id");
            tabela.HasCheckConstraint("ck_atribuicoes_do_julgamento_cifra", RestricaoDoTextoCifrado.Tamanho("justificativa_cifrada"));
            tabela.HasCheckConstraint("ck_atribuicoes_do_julgamento_justificativa",
                "atribuicao_anterior_id IS NULL OR justificativa_cifrada IS NOT NULL OR assumida_por_substituicao");
        });
        builder.HasKey(a => a.Id);
    }

    private static void ConfigurarIdentificadores(EntityTypeBuilder<AtribuicaoDoJulgamento> builder)
    {
        builder.Property(a => a.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador da atribuição.");
        builder.Property(a => a.JulgamentoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Julgamento atribuído.");
        builder.Property(a => a.DesignacaoId).HasComment("Designação de quem recebeu o recurso.");
        builder.Property(a => a.AtribuicaoAnteriorId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Atribuição do mesmo julgamento que esta sucede, vazia na primeira.");
        builder.Property(a => a.AssumidaPorSubstituicao).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Indica que o recurso foi assumido em substituição a quem estava com ele.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<AtribuicaoDoJulgamento> builder)
    {
        builder.Property(a => a.AtribuidaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Emissor da conta de quem atribuiu ou assumiu.");
        builder.Property(a => a.AtribuidaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Conta de quem atribuiu ou assumiu.");
        builder.Property(a => a.AtribuidaEm).HasComment("Instante em que o recurso foi atribuído ou assumido.");
        builder.Property(a => a.Justificativa).HasColumnName("justificativa_cifrada").HasColumnType("bytea")
            .HasConversion(texto => texto!.ParaBytes(), bytes => TextoSensivelCifrado.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Identificador)
            .HasComment("Justificativa de quem atribuiu, guardada cifrada, vazia quando a própria pessoa assumiu o recurso.");
    }

    // A ligação com o julgamento é declarada no julgamento, que carrega a coleção.
    private static void ConfigurarVinculos(EntityTypeBuilder<AtribuicaoDoJulgamento> builder) =>
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(a => a.DesignacaoId)
            .HasConstraintName("fk_atribuicoes_do_julgamento_designacao").OnDelete(DeleteBehavior.Restrict);

    private static void ConfigurarSucessao(EntityTypeBuilder<AtribuicaoDoJulgamento> builder)
    {
        builder.HasAlternateKey(a => new { a.Id, a.JulgamentoId }).HasName("uq_atribuicoes_do_julgamento_julgamento");
        builder.HasOne<AtribuicaoDoJulgamento>().WithMany().HasForeignKey(a => new { a.AtribuicaoAnteriorId, a.JulgamentoId })
            .HasPrincipalKey(a => new { a.Id, a.JulgamentoId })
            .HasConstraintName("fk_atribuicoes_do_julgamento_anterior").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.JulgamentoId, "PrimeiraAtribuicao").IsUnique().HasFilter("atribuicao_anterior_id IS NULL")
            .HasDatabaseName("ux_atribuicoes_do_julgamento_primeira");
        builder.HasIndex(a => new { a.AtribuicaoAnteriorId, a.JulgamentoId }).IsUnique().HasFilter("atribuicao_anterior_id IS NOT NULL")
            .HasDatabaseName("ux_atribuicoes_do_julgamento_anterior");
    }

    private static void ConfigurarIndicesDeApoio(EntityTypeBuilder<AtribuicaoDoJulgamento> builder)
    {
        builder.HasIndex(a => a.JulgamentoId, "AtribuicoesDoJulgamento").HasDatabaseName("ix_atribuicoes_do_julgamento_julgamento");
        builder.HasIndex(a => a.DesignacaoId).HasDatabaseName("ix_atribuicoes_do_julgamento_designacao");
    }
}

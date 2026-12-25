namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

public sealed class DevolucaoDaAvaliacaoConfiguration : IEntityTypeConfiguration<DevolucaoDaAvaliacao>
{
    public void Configure(EntityTypeBuilder<DevolucaoDaAvaliacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarParecer(builder);
        ConfigurarVotacao(builder);
        ConfigurarAutoria(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<DevolucaoDaAvaliacao> builder)
    {
        builder.ToTable("devolucoes_da_avaliacao", static tabela =>
        {
            tabela.HasComment("Devoluções de cadastros decididos para nova análise. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_devolucoes_da_avaliacao_cifra", RestricaoDoTextoCifrado.Tamanho("justificativa_cifrada"));
            tabela.HasCheckConstraint("ck_devolucoes_da_avaliacao_parecer_ou_votacao", "num_nonnulls(parecer_id, votacao_id) = 1");
        });
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador da devolução.");
    }

    // Um parecer deixa de valer por devolução uma só vez.
    private static void ConfigurarParecer(EntityTypeBuilder<DevolucaoDaAvaliacao> builder)
    {
        builder.Property(d => d.AvaliacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Avaliação devolvida.");
        builder.Property(d => d.ParecerId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Parecer da mesma avaliação que valia até a devolução; vazio quando se devolve uma votação sem parecer.");
        builder.HasOne<ParecerDaBanca>().WithMany().HasForeignKey(d => new { d.ParecerId, d.AvaliacaoId })
            .HasPrincipalKey(p => new { p.Id, p.AvaliacaoId })
            .HasConstraintName("fk_devolucoes_da_avaliacao_parecer").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => new { d.ParecerId, d.AvaliacaoId }).IsUnique().HasDatabaseName("ux_devolucoes_da_avaliacao_parecer");
        builder.HasIndex(d => d.AvaliacaoId).HasDatabaseName("ix_devolucoes_da_avaliacao_avaliacao");
    }

    // A votação sem parecer também se devolve uma só vez.
    private static void ConfigurarVotacao(EntityTypeBuilder<DevolucaoDaAvaliacao> builder)
    {
        builder.Property(d => d.VotacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Votação da mesma avaliação devolvida sem parecer; vazia quando a devolução é de um parecer.");
        builder.HasOne<VotacaoDaAvaliacao>().WithMany().HasForeignKey(d => new { d.VotacaoId, d.AvaliacaoId })
            .HasPrincipalKey(v => new { v.Id, v.AvaliacaoId })
            .HasConstraintName("fk_devolucoes_da_avaliacao_votacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => new { d.VotacaoId, d.AvaliacaoId }).IsUnique().HasFilter("votacao_id IS NOT NULL")
            .HasDatabaseName("ux_devolucoes_da_avaliacao_votacao");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<DevolucaoDaAvaliacao> builder)
    {
        builder.Property(d => d.DevolvidaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Emissor da conta de quem devolveu.");
        builder.Property(d => d.DevolvidaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Conta de quem devolveu.");
        builder.Property(d => d.DevolvidaEm).HasComment("Instante em que o cadastro foi devolvido.");
        builder.Property(d => d.Justificativa).HasColumnName("justificativa_cifrada").HasColumnType("bytea").IsRequired()
            .HasConversion(texto => texto.ParaBytes(), bytes => TextoSensivelCifrado.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Justificativa de quem devolveu, guardada cifrada.");
    }
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class ReaberturaDaPreAnaliseConfiguration : IEntityTypeConfiguration<ReaberturaDaPreAnalise>
{
    public void Configure(EntityTypeBuilder<ReaberturaDaPreAnalise> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("reaberturas_da_pre_analise", static tabela =>
        {
            tabela.HasComment(
                "Pré-análises concluídas que voltaram a ser conferidas, por quem concluiu ou por devolução. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_reaberturas_da_pre_analise_cifra", RestricaoDoTextoCifrado.Tamanho("justificativa_cifrada"));
        });
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador da reabertura.");
        ConfigurarConclusao(builder);
        ConfigurarAutoria(builder);
    }

    // Uma conclusão se reabre uma só vez, e a chave composta impede reabrir a de outra avaliação.
    private static void ConfigurarConclusao(EntityTypeBuilder<ReaberturaDaPreAnalise> builder)
    {
        builder.Property(r => r.AvaliacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Avaliação reaberta.");
        builder.Property(r => r.ConclusaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Conclusão da mesma avaliação que se reabriu.");
        builder.HasOne<ConclusaoDaPreAnalise>().WithMany().HasForeignKey(r => new { r.ConclusaoId, r.AvaliacaoId })
            .HasPrincipalKey(c => new { c.Id, c.AvaliacaoId })
            .HasConstraintName("fk_reaberturas_da_pre_analise_conclusao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.ConclusaoId, r.AvaliacaoId }).IsUnique()
            .HasDatabaseName("ux_reaberturas_da_pre_analise_conclusao");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<ReaberturaDaPreAnalise> builder)
    {
        builder.Property(r => r.RegistradaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Emissor da conta de quem reabriu.");
        builder.Property(r => r.RegistradaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Conta de quem reabriu.");
        builder.Property(r => r.ReabertaEm).HasComment("Instante em que a pré-análise foi reaberta.");
        builder.Property(r => r.Justificativa).HasColumnName("justificativa_cifrada").HasColumnType("bytea")
            .HasConversion(texto => texto!.ParaBytes(), bytes => TextoSensivelCifrado.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Justificativa de quem devolveu, guardada cifrada, vazia quando quem concluiu reabriu.");
    }
}

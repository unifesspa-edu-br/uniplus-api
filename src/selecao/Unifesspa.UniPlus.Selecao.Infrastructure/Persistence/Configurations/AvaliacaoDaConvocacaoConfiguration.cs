namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class AvaliacaoDaConvocacaoConfiguration : IEntityTypeConfiguration<AvaliacaoDaConvocacao>
{
    public void Configure(EntityTypeBuilder<AvaliacaoDaConvocacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("avaliacoes_da_convocacao", static tabela => tabela.HasComment("Avaliação de cada convocação pela banca que a recebeu."));
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador da avaliação.");
        builder.Property(a => a.EncaminhamentoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Encaminhamento avaliado.");
        builder.HasOne<EncaminhamentoDaConvocacao>().WithOne().HasForeignKey<AvaliacaoDaConvocacao>(a => a.EncaminhamentoId)
            .HasConstraintName("fk_avaliacoes_da_convocacao_encaminhamento").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.EncaminhamentoId).IsUnique().HasDatabaseName("ux_avaliacoes_da_convocacao_encaminhamento");
        // Concorrência otimista pela coluna de sistema xmin (ADR-0119).
        builder.Property<uint>("Version").IsRowVersion();
    }
}

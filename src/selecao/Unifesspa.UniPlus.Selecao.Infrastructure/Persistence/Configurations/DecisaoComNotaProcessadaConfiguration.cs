namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class DecisaoComNotaProcessadaConfiguration : IEntityTypeConfiguration<DecisaoComNotaProcessada>
{
    public void Configure(EntityTypeBuilder<DecisaoComNotaProcessada> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("decisoes_com_nota_processadas", t => t.HasComment("Decisões de recurso com nota já processadas, favoráveis ou desfavoráveis."));
        builder.HasKey(c => c.DecisaoId);
        builder.Property(c => c.DecisaoId).ValueGeneratedNever().HasComment("Identificador da decisão de recurso processada.");
        builder.HasOne<DecisaoDeRecurso>().WithOne().HasForeignKey<DecisaoComNotaProcessada>(c => c.DecisaoId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_decisoes_com_nota_processadas_decisao");
    }
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class PortariaDeDesignacaoConfiguration : IEntityTypeConfiguration<PortariaDeDesignacao>
{
    public void Configure(EntityTypeBuilder<PortariaDeDesignacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("portarias_de_designacao", tabela => tabela.HasComment("Portarias que fundamentam designações em bancas do processo seletivo."));
        builder.HasKey(portaria => portaria.Id);
        builder.Property(portaria => portaria.Id).ValueGeneratedNever().HasComment("Identifica o registro da portaria que fundamenta designações para bancas.");
        builder.Property(portaria => portaria.ProcessoSeletivoId).HasComment("Processo seletivo da portaria.");
        builder.Property(portaria => portaria.Numero).HasMaxLength(PortariaDeDesignacao.NumeroMaximoDeCaracteres).IsRequired().HasComment("Identificador oficial completo da portaria.");
        builder.Property(portaria => portaria.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(portaria => portaria.UpdatedAt).HasComment("Data e hora da última atualização.");
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(portaria => portaria.ProcessoSeletivoId)
            .HasConstraintName("fk_portarias_de_designacao_processo").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(portaria => new { portaria.ProcessoSeletivoId, portaria.Numero }).IsUnique()
            .HasDatabaseName("ux_portarias_de_designacao_processo_numero");
    }
}

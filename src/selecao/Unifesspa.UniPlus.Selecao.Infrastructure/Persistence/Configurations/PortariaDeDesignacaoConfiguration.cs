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
        builder.HasAlternateKey(portaria => new { portaria.Id, portaria.ProcessoSeletivoId }).HasName("uq_portarias_processo");
        builder.Property(portaria => portaria.Id).ValueGeneratedNever().HasComment("Identifica o registro da portaria que fundamenta designações para bancas.");
        builder.Property(portaria => portaria.ProcessoSeletivoId).HasComment("Processo seletivo da portaria.");
        builder.Property(portaria => portaria.Numero).HasMaxLength(PortariaDeDesignacao.NumeroMaximoDeCaracteres).IsRequired().HasComment("Identificador oficial completo da portaria.");
        builder.Property(portaria => portaria.Data).HasColumnName("data_da_portaria").HasComment("Data da portaria; vazia somente nas gravadas apenas com o número.");
        builder.Property<uint>("Version").IsRowVersion();
        builder.Property(portaria => portaria.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(portaria => portaria.UpdatedAt).HasComment("Data e hora da última atualização.");
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(portaria => portaria.ProcessoSeletivoId)
            .HasConstraintName("fk_portarias_de_designacao_processo").OnDelete(DeleteBehavior.Restrict);
        ConfigurarColecoes(builder);
        builder.HasIndex(portaria => new { portaria.ProcessoSeletivoId, portaria.Numero }).IsUnique()
            .HasDatabaseName("ux_portarias_de_designacao_processo_numero");
    }

    private static void ConfigurarColecoes(EntityTypeBuilder<PortariaDeDesignacao> builder)
    {
        builder.HasMany(portaria => portaria.Analises).WithOne().HasForeignKey(analise => new { analise.PortariaId, analise.ProcessoSeletivoId })
            .HasPrincipalKey(portaria => new { portaria.Id, portaria.ProcessoSeletivoId })
            .HasConstraintName("fk_analises_da_portaria_portaria").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(portaria => portaria.Pessoas).WithOne().HasForeignKey(pessoa => new { pessoa.PortariaId, pessoa.ProcessoSeletivoId })
            .HasPrincipalKey(portaria => new { portaria.Id, portaria.ProcessoSeletivoId })
            .HasConstraintName("fk_pessoas_da_portaria_portaria").OnDelete(DeleteBehavior.Restrict);
    }
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Configuração EF Core do cálculo da classificação que cada ato publicou.</summary>
public sealed class PublicacaoDoCalculoConfiguration : IEntityTypeConfiguration<PublicacaoDoCalculo>
{
    public void Configure(EntityTypeBuilder<PublicacaoDoCalculo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarVinculos(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<PublicacaoDoCalculo> builder)
    {
        builder.ToTable("publicacoes_do_calculo", static tabela =>
            tabela.HasComment("Cálculo da classificação que cada ato de resultado publicou, gravado com o ato. Só recebe linhas: a correção do ato repete o cálculo em linha própria."));
        builder.HasKey(p => p.AtoDoProcessoId).HasName("pk_publicacoes_do_calculo");
        builder.Property(p => p.AtoDoProcessoId).ValueGeneratedNever().HasComment("Ato que publicou o cálculo; cada ato publica no máximo um.");
        builder.Property(p => p.ProcessoSeletivoId).HasComment("Processo seletivo do ato e do cálculo.");
        builder.Property(p => p.CalculoId).HasComment("Cálculo da classificação publicado pelo ato.");
    }

    // As chaves estrangeiras levam o processo: o banco recusa ligar ato e cálculo de processos diferentes.
    private static void ConfigurarVinculos(EntityTypeBuilder<PublicacaoDoCalculo> builder)
    {
        builder.HasOne<AtoDoProcesso>().WithMany().HasForeignKey(p => new { p.AtoDoProcessoId, p.ProcessoSeletivoId })
            .HasPrincipalKey(a => new { a.Id, a.ProcessoSeletivoId })
            .HasConstraintName("fk_publicacoes_do_calculo_ato").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CalculoDaClassificacao>().WithMany().HasForeignKey(p => new { p.CalculoId, p.ProcessoSeletivoId })
            .HasPrincipalKey(c => new { c.Id, c.ProcessoSeletivoId })
            .HasConstraintName("fk_publicacoes_do_calculo_calculo").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<PublicacaoDoCalculo> builder)
    {
        // O EF Core cria um índice para cada chave estrangeira; aqui ele só recebe nome.
        builder.HasIndex(p => new { p.AtoDoProcessoId, p.ProcessoSeletivoId }).HasDatabaseName("ix_publicacoes_do_calculo_ato");
        // Não é único: as correções do ato repetem o cálculo.
        builder.HasIndex(p => new { p.CalculoId, p.ProcessoSeletivoId }).HasDatabaseName("ix_publicacoes_do_calculo_calculo");
    }
}

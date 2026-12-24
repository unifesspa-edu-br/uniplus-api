namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class IntegranteDaVotacaoConfiguration : IEntityTypeConfiguration<IntegranteDaVotacao>
{
    public void Configure(EntityTypeBuilder<IntegranteDaVotacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarOcupacao(builder);
        ConfigurarVinculos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<IntegranteDaVotacao> builder)
    {
        builder.ToTable("integrantes_da_votacao", static tabela =>
        {
            tabela.HasComment(
                "Quem ocupou lugar na banca em cada votação encerrada, do primeiro voto ao encerramento. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_integrantes_da_votacao_periodo", "integrou_de <= integrou_ate");
        });
        builder.HasKey(integrante => integrante.Id);
        builder.Property(integrante => integrante.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador do registro.");
        builder.Property(integrante => integrante.VotacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Votação encerrada.");
    }

    private static void ConfigurarOcupacao(EntityTypeBuilder<IntegranteDaVotacao> builder)
    {
        builder.Property(integrante => integrante.LugarId).HasComment("Primeira designação do lugar da banca, que o identifica.");
        builder.Property(integrante => integrante.DesignacaoId).HasComment("Designação de quem ocupou o lugar.");
        builder.Property(integrante => integrante.Votou).HasComment("Se o voto que conta no lugar foi dado nesta ocupação.");
        builder.Property(integrante => integrante.IntegrouDe).HasComment("Começo da ocupação dentro da votação.");
        builder.Property(integrante => integrante.IntegrouAte).HasComment("Fim da ocupação dentro da votação.");
        builder.HasIndex(integrante => new
        {
            integrante.VotacaoId,
            integrante.LugarId,
            integrante.DesignacaoId,
            integrante.IntegrouDe,
        }).IsUnique().HasDatabaseName("ux_integrantes_da_votacao_ocupacao");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<IntegranteDaVotacao> builder)
    {
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(integrante => integrante.LugarId)
            .HasConstraintName("fk_integrantes_da_votacao_lugar").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(integrante => integrante.DesignacaoId)
            .HasConstraintName("fk_integrantes_da_votacao_designacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(integrante => integrante.LugarId).HasDatabaseName("ix_integrantes_da_votacao_lugar");
        builder.HasIndex(integrante => integrante.DesignacaoId).HasDatabaseName("ix_integrantes_da_votacao_designacao");
    }
}

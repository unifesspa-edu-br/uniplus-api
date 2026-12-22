namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class PrazoDeRecursoConfiguration : IEntityTypeConfiguration<PrazoDeRecurso>
{
    public void Configure(EntityTypeBuilder<PrazoDeRecurso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarVinculos(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<PrazoDeRecurso> builder)
    {
        builder.ToTable("prazos_de_recurso", tabela =>
        {
            tabela.HasComment("Prazo de recurso aberto pela publicação de um resultado preliminar, gravado com o ato e nunca alterado nem apagado.");
            tabela.HasCheckConstraint(
                "ck_prazos_de_recurso_periodo", "inicio_da_admissao <= inicio_da_contagem AND inicio_da_contagem < fim_exclusivo");
        });
        builder.HasKey(prazo => prazo.Id);
        builder.HasAlternateKey(prazo => new { prazo.Id, prazo.ProcessoSeletivoId }).HasName("uq_prazos_de_recurso_id_processo");
        builder.Ignore(prazo => prazo.Periodo);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<PrazoDeRecurso> builder)
    {
        builder.Property(prazo => prazo.Id).ValueGeneratedNever().HasComment("Identificador do prazo.");
        builder.Property(prazo => prazo.ProcessoSeletivoId).HasComment("Processo seletivo a que o prazo pertence.");
        builder.Property(prazo => prazo.AtoId).HasComment("Ato que publicou o resultado preliminar e abriu o prazo.");
        builder.Property(prazo => prazo.VersaoConfiguracaoId).HasComment("Versão da configuração do processo que rege o prazo.");
        builder.Property(prazo => prazo.InicioDaAdmissao).HasColumnType("timestamp with time zone")
            .HasComment("Primeiro instante em que o recurso é aceito, igual ao da publicação do ato.");
        builder.Property(prazo => prazo.InicioDaContagem).HasColumnType("timestamp with time zone")
            .HasComment("Instante em que a contagem do prazo começa.");
        builder.Property(prazo => prazo.FimExclusivo).HasColumnType("timestamp with time zone")
            .HasComment("Primeiro instante em que o recurso não é mais aceito.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<PrazoDeRecurso> builder)
    {
        builder.HasOne<AtoDoProcesso>().WithMany().HasForeignKey(prazo => prazo.AtoId)
            .HasConstraintName("fk_prazos_de_recurso_ato").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(prazo => new { prazo.VersaoConfiguracaoId, prazo.ProcessoSeletivoId })
            .HasPrincipalKey(versao => new { versao.Id, versao.ProcessoSeletivoId })
            .HasConstraintName("fk_prazos_de_recurso_versao_processo").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<PrazoDeRecurso> builder)
    {
        builder.HasIndex(prazo => prazo.AtoId).IsUnique().HasDatabaseName("ux_prazos_de_recurso_ato");
        builder.HasIndex(prazo => prazo.ProcessoSeletivoId).HasDatabaseName("ix_prazos_de_recurso_processo");
        builder.HasIndex(prazo => new { prazo.VersaoConfiguracaoId, prazo.ProcessoSeletivoId }).HasDatabaseName("ix_prazos_de_recurso_versao_processo");
    }
}

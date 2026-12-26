namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal sealed class RecursoApresentadoConfiguration : IEntityTypeConfiguration<RecursoApresentado>
{
    public void Configure(EntityTypeBuilder<RecursoApresentado> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("recursos_apresentados", static tabela => tabela.HasComment(
            "Recurso que a pessoa candidata apresentou num prazo. A linha nunca é alterada nem apagada; o conteúdo fica nas versões."));
        ConfigurarColunas(builder);
        ConfigurarPartes(builder);
        ConfigurarVinculos(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<RecursoApresentado> builder)
    {
        builder.HasKey(recurso => recurso.Id);
        builder.Property(recurso => recurso.Id).ValueGeneratedNever().HasComment("Identificador do recurso.");
        builder.Property(recurso => recurso.ProcessoSeletivoId).HasComment("Processo seletivo da inscrição e do prazo.");
        builder.Property(recurso => recurso.InscricaoId).HasComment("Inscrição de quem recorre.");
        builder.Property(recurso => recurso.PrazoDeRecursoId).HasComment("Prazo em que o recurso foi apresentado.");
        builder.Property(recurso => recurso.ComprovanteInscricaoId)
            .HasComment("Último comprovante da inscrição na apresentação do recurso; guarda os dados da inscrição daquele momento.");
        builder.Property(recurso => recurso.ApresentadoEm).HasComment("Instante da primeira apresentação.");
        builder.Ignore(recurso => recurso.VersaoAtual);
    }

    private static void ConfigurarPartes(EntityTypeBuilder<RecursoApresentado> builder)
    {
        builder.HasAlternateKey(recurso => new { recurso.Id, recurso.ProcessoSeletivoId, recurso.InscricaoId })
            .HasName("uq_recursos_apresentados_id_processo_inscricao");
        builder.HasMany(recurso => recurso.Decisoes).WithOne()
            .HasForeignKey(decisao => new { decisao.RecursoId, decisao.ProcessoSeletivoId, decisao.InscricaoId })
            .HasPrincipalKey(recurso => new { recurso.Id, recurso.ProcessoSeletivoId, recurso.InscricaoId })
            .HasConstraintName("fk_decisoes_recorridas_recurso").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(recurso => recurso.Versoes).WithOne().HasForeignKey(versao => versao.RecursoId)
            .HasConstraintName("fk_versoes_do_recurso_recurso").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<RecursoApresentado> builder)
    {
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(recurso => new { recurso.InscricaoId, recurso.ProcessoSeletivoId })
            .HasPrincipalKey(inscricao => new { inscricao.Id, inscricao.ProcessoSeletivoId })
            .HasConstraintName("fk_recursos_apresentados_inscricao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PrazoDeRecurso>().WithMany().HasForeignKey(recurso => new { recurso.PrazoDeRecursoId, recurso.ProcessoSeletivoId })
            .HasPrincipalKey(prazo => new { prazo.Id, prazo.ProcessoSeletivoId })
            .HasConstraintName("fk_recursos_apresentados_prazo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ComprovanteInscricao>().WithMany().HasForeignKey(recurso => recurso.ComprovanteInscricaoId)
            .HasConstraintName("fk_recursos_apresentados_comprovante").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<RecursoApresentado> builder)
    {
        builder.HasIndex(recurso => new { recurso.InscricaoId, recurso.PrazoDeRecursoId }).IsUnique()
            .HasDatabaseName(IRecursosApresentados.ChaveDaInscricaoNoPrazo);
        builder.HasIndex(recurso => new { recurso.InscricaoId, recurso.ProcessoSeletivoId })
            .HasDatabaseName("ix_recursos_apresentados_inscricao_processo");
        builder.HasIndex(recurso => new { recurso.PrazoDeRecursoId, recurso.ProcessoSeletivoId })
            .HasDatabaseName("ix_recursos_apresentados_prazo_processo");
        builder.HasIndex(recurso => recurso.ComprovanteInscricaoId).HasDatabaseName("ix_recursos_apresentados_comprovante");
    }
}

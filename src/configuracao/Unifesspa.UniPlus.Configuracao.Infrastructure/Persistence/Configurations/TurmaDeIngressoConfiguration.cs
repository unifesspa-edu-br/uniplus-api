namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

internal sealed class TurmaDeIngressoConfiguration : IEntityTypeConfiguration<TurmaDeIngresso>
{
    public void Configure(EntityTypeBuilder<TurmaDeIngresso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("turmas_de_ingresso", tabela =>
        {
            tabela.HasComment("Turmas de ingresso declaradas para uma oferta de curso.");
            ConfigurarChecks(tabela);
        });
        builder.HasKey(t => t.Id);
        ConfigurarColunas(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<TurmaDeIngresso> builder)
    {
        builder.Property(t => t.Id).HasComment("Identificador da turma no Uni+.");
        builder.Property(t => t.OfertaCursoId).HasComment("Oferta à qual pertence a turma.");
        builder.Property(t => t.Numero).HasComment("Número da turma, único na oferta e no ano.");
        builder.Property(t => t.Nome).HasMaxLength(200).IsRequired().HasComment("Nome informado para a turma.");
        builder.Property(t => t.NomeParaComparacao).UseCollation("C").IsRequired().HasComment("Nome normalizado para comparação.");
        builder.Property(t => t.AnoDeIngresso).HasComment("Ano de ingresso da turma.");
        builder.Property(t => t.PeriodoDeIngresso).HasComment("Período de ingresso da turma.");
        builder.Property(t => t.TotalDeVagas).HasComment("Vagas reservadas para a turma.");
        builder.Property(t => t.IdentificadorDoCurriculoNoSistemaAcademico).HasMaxLength(50).IsRequired().HasComment("Identificador do currículo no sistema acadêmico.");
        builder.Property(t => t.CreatedAt).HasComment("Instante de criação da turma.");
        builder.Property(t => t.UpdatedAt).HasComment("Instante da última alteração da turma.");
    }

    private static void ConfigurarIndices(EntityTypeBuilder<TurmaDeIngresso> builder)
    {
        builder.HasIndex(t => new { t.OfertaCursoId, t.AnoDeIngresso, t.Numero }).IsUnique().HasDatabaseName("ux_turmas_de_ingresso_oferta_ano_numero");
        builder.HasIndex(t => new { t.OfertaCursoId, t.AnoDeIngresso, t.PeriodoDeIngresso, t.NomeParaComparacao }).IsUnique().HasDatabaseName("ux_turmas_de_ingresso_oferta_ano_periodo_nome");
    }

    private static void ConfigurarChecks(TableBuilder<TurmaDeIngresso> tabela)
    {
        tabela.HasCheckConstraint("ck_turmas_de_ingresso_numero", "numero BETWEEN 1 AND 99");
        tabela.HasCheckConstraint("ck_turmas_de_ingresso_ano", "ano_de_ingresso BETWEEN 2000 AND 2100");
        tabela.HasCheckConstraint("ck_turmas_de_ingresso_periodo", "periodo_de_ingresso BETWEEN 1 AND 4");
        tabela.HasCheckConstraint("ck_turmas_de_ingresso_vagas", "total_de_vagas > 0");
        tabela.HasCheckConstraint("ck_turmas_de_ingresso_nome", "length(btrim(nome)) > 0");
        tabela.HasCheckConstraint("ck_turmas_de_ingresso_curriculo", "length(btrim(identificador_do_curriculo_no_sistema_academico)) > 0");
    }
}

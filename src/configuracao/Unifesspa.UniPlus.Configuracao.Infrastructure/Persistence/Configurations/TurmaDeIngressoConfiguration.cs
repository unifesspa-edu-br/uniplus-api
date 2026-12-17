namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// Configuração EF Core da tabela <c>turmas_de_ingresso</c>: as turmas de ingresso de cada oferta de curso (ADR-0066,
/// Emenda 2). Sem exclusão lógica: a exclusão da turma é física. Os limites do domínio se repetem em restrições de
/// conferência, para o banco recusar a gravação feita fora do domínio; a soma das vagas do ano não cabe em restrição e fica
/// com a trava da linha da oferta.
/// </summary>
internal sealed class TurmaDeIngressoConfiguration : IEntityTypeConfiguration<TurmaDeIngresso>
{
    internal const string NomeParaComparacaoPropriedade = "NomeParaComparacao";

    private const int NomeMaxLength = 200;
    private const int CurriculoMaxLength = 50;
    private const int AuditUserMaxLength = 255;

    public void Configure(EntityTypeBuilder<TurmaDeIngresso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("turmas_de_ingresso", ConfigurarChecks);
        builder.HasKey(t => t.Id);
        ConfigurarCampos(builder);
        ConfigurarCamposDoIngresso(builder);
        ConfigurarNomeParaComparacao(builder);
        ConfigurarAuditoria(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarChecks(TableBuilder<TurmaDeIngresso> table)
    {
        table.HasComment(
            "Turma de ingresso declarada na oferta de curso: quantas vagas há em cada entrada, em que ano e período do calendário "
            + "do sistema acadêmico, e com que currículo.");
        table.HasCheckConstraint("ck_turmas_de_ingresso_numero", "numero BETWEEN 1 AND 99");
        table.HasCheckConstraint("ck_turmas_de_ingresso_ano_de_ingresso", "ano_de_ingresso BETWEEN 2000 AND 2100");
        table.HasCheckConstraint("ck_turmas_de_ingresso_periodo_de_ingresso", "periodo_de_ingresso BETWEEN 1 AND 4");
        table.HasCheckConstraint("ck_turmas_de_ingresso_total_de_vagas", "total_de_vagas >= 1");
        table.HasCheckConstraint("ck_turmas_de_ingresso_nome", "nome = btrim(nome) AND nome <> ''");
        table.HasCheckConstraint(
            "ck_turmas_de_ingresso_curriculo",
            "identificador_do_curriculo_no_sistema_academico = btrim(identificador_do_curriculo_no_sistema_academico) "
            + "AND identificador_do_curriculo_no_sistema_academico <> ''");
    }

    private static void ConfigurarCampos(EntityTypeBuilder<TurmaDeIngresso> builder)
    {
        // O identificador nasce no domínio: sem ValueGeneratedNever o EF trataria a turma nova, achada pela coleção da oferta, como
        // linha existente e emitiria UPDATE.
        builder.Property(t => t.Id).ValueGeneratedNever().HasComment("Identificador da turma de ingresso no Uni+; é o que o envio ao sistema acadêmico cita.");
        builder.Property(t => t.OfertaCursoId).IsRequired()
            .HasComment("Oferta de curso a que a turma pertence.");
        builder.Property(t => t.Numero).HasColumnType("smallint").IsRequired()
            .HasComment("Número da turma, de 1 a 99; único na oferta e no ano de ingresso, e recomeça a cada ano.");
        builder.Property(t => t.Nome).HasMaxLength(NomeMaxLength).IsRequired()
            .HasComment("Nome da turma, sem espaços nas pontas; único na oferta, no ano e no período de ingresso.");
    }

    private static void ConfigurarCamposDoIngresso(EntityTypeBuilder<TurmaDeIngresso> builder)
    {
        builder.Property(t => t.AnoDeIngresso).HasColumnType("smallint").IsRequired()
            .HasComment("Ano em que as pessoas entram, de 2000 a 2100.");
        builder.Property(t => t.PeriodoDeIngresso).HasColumnType("smallint").IsRequired()
            .HasComment("Período do calendário de 4 períodos do sistema acadêmico, de 1 a 4; 2 e 4 são os semestres regulares.");
        builder.Property(t => t.TotalDeVagas).IsRequired()
            .HasComment("Quantas vagas a turma tem, no mínimo 1; a soma das turmas do ano não passa das vagas anuais autorizadas da oferta.");
        builder.Property(t => t.IdentificadorDoCurriculoNoSistemaAcademico).HasMaxLength(CurriculoMaxLength).IsRequired()
            .HasComment("Identificador do currículo no sistema acadêmico, informado pela gestão e guardado sem interpretação; nunca deduzido.");
    }

    // O nome na forma de comparação (sem acento e em minúsculas, pela função da plataforma), gerada pelo banco: o índice único
    // do nome não diferencia maiúsculas, minúsculas e acentos, como a conferência do domínio.
    private static void ConfigurarNomeParaComparacao(EntityTypeBuilder<TurmaDeIngresso> builder)
    {
        builder.Property<string>(NomeParaComparacaoPropriedade)
            .HasColumnName("nome_para_comparacao")
            .HasMaxLength(NomeMaxLength)
            .UseCollation("C")
            .IsRequired()
            .HasComputedColumnSql(NormalizacaoTextual.ExpressaoSql("nome"), stored: true)
            .HasComment("Forma normalizada de nome (sem acento e em minúsculas, pela função da plataforma), gerada pelo banco; sustenta a unicidade do nome.");
    }

    private static void ConfigurarAuditoria(EntityTypeBuilder<TurmaDeIngresso> builder)
    {
        builder.Property(t => t.CreatedBy).HasMaxLength(AuditUserMaxLength);
        builder.Property(t => t.UpdatedBy).HasMaxLength(AuditUserMaxLength);
    }

    // O primeiro índice único serve também à chave estrangeira e à listagem, que ordena por ano e número.
    private static void ConfigurarIndices(EntityTypeBuilder<TurmaDeIngresso> builder)
    {
        builder.HasIndex(t => new { t.OfertaCursoId, t.AnoDeIngresso, t.Numero })
            .IsUnique()
            .HasDatabaseName(RestricoesDoBanco.TurmaDeIngressoNumeroNoAno);

        builder.HasIndex(NomeParaComparacaoPropriedade, nameof(TurmaDeIngresso.OfertaCursoId), nameof(TurmaDeIngresso.AnoDeIngresso), nameof(TurmaDeIngresso.PeriodoDeIngresso))
            .IsUnique()
            .HasDatabaseName(RestricoesDoBanco.TurmaDeIngressoNomeNoPeriodo);
    }
}

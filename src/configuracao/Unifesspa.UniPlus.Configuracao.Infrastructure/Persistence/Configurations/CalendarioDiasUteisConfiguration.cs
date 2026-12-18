namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via EF Core ModelBuilder.ApplyConfigurationsFromAssembly por reflection.")]
internal sealed class CalendarioDiasUteisConfiguration : IEntityTypeConfiguration<CalendarioDiasUteis>
{
    private const int VersaoDoCalendarioMaxLength = 60;

    public void Configure(EntityTypeBuilder<CalendarioDiasUteis> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable("calendarios_de_dias_uteis", table => table.HasCheckConstraint(
            "ck_calendarios_de_dias_uteis_cobertura_completa_e_ordenada",
            "(inicio_da_cobertura IS NULL AND fim_da_cobertura IS NULL) OR (inicio_da_cobertura IS NOT NULL AND fim_da_cobertura IS NOT NULL AND inicio_da_cobertura <= fim_da_cobertura)"));
        builder.HasKey(c => c.Id);

        builder.Property(c => c.VersaoDoCalendario).HasColumnName("versao_do_calendario").HasMaxLength(VersaoDoCalendarioMaxLength).IsRequired();
        builder.Property(c => c.Vigente).IsRequired();

        builder.OwnsOne(c => c.Cobertura, cobertura =>
        {
            cobertura.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
            cobertura.Property(c => c.Inicio).HasColumnName("inicio_da_cobertura").HasColumnType("date");
            cobertura.Property(c => c.Fim).HasColumnName("fim_da_cobertura").HasColumnType("date");
        });

        // Token de concorrência otimista mapeado para a coluna de sistema `xmin` do
        // Postgres (shadow property `uint` + IsRowVersion — convenção do provider
        // Npgsql, sem coluna/migration própria): MarcarVigenteCalendarioDiasUteisCommandHandler
        // e RemoverCalendarioDiasUteisCommandHandler podem, em corrida, ler e mutar o
        // MESMO registro (ex.: ativar um calendário enquanto ele é removido) sem colidir
        // com a exclusion constraint de vigência, que só cobre a unicidade entre
        // registros DIFERENTES. Com xmin, quem confirma por último recebe
        // DbUpdateConcurrencyException em vez de sobrescrever silenciosamente o
        // resultado do outro.
        builder.Property<uint>("Version").IsRowVersion();

        // Auditoria (IAuditableEntity)

        // Auditoria (IAuditableEntity)
        builder.Property(c => c.CreatedBy).HasMaxLength(255);
        builder.Property(c => c.UpdatedBy).HasMaxLength(255);

        // Dias não úteis do calendário: append-only pela vida do calendário — a lista nasce
        // no Criar e só cresce depois, via IncluirDiaNaoUtil; nunca edita
        // ou remove linha existente.
        // ClientNoAction (não Restrict/Cascade): com a coleção já rastreada,
        // Restrict/NoAction lançam "required relationship severed" ao marcar o
        // CalendarioDiasUteis como Deleted, ANTES de o interceptor convertê-lo em
        // soft-delete; ClientNoAction deixa o interceptor converter em UPDATE e os
        // dias não úteis permanecem intactos (mesmo padrão de Unidade.Historico).
        builder.HasMany(c => c.DiasNaoUteis)
            .WithOne()
            .HasForeignKey(d => d.CalendarioDiasUteisId)
            .HasConstraintName("fk_dias_nao_uteis_calendario_de_dias_uteis")
            .OnDelete(DeleteBehavior.ClientNoAction);
        builder.Navigation(c => c.DiasNaoUteis)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // No máximo um calendário vivo é vigente: EXCLUDE constraint GiST DEFERRABLE
        // INITIALLY DEFERRED (ex_calendarios_de_dias_uteis_vigente_unico), criada pelo
        // script 001_vigencia_unica_do_calendario.sql — de propósito AUSENTE daqui como HasIndex().IsUnique(),
        // mesmo padrão de ex_regras_de_comprovacao_irmaos_ordem (RegraDeComprovacaoConfiguration.cs) e
        // ex_tipos_de_ato_publicado_codigo_vigencia (TipoAtoPublicadoConfiguration.cs), que o
        // Fluent API do EF Core não modela. Um índice único comum é verificado
        // por-statement: MarcarVigenteCalendarioDiasUteisCommandHandler desmarca o
        // vigente anterior e marca o novo na MESMA SaveChangesAsync, e o EF Core não
        // garante que o UPDATE de desmarcar execute antes do de marcar — com um índice
        // não-deferível, a ordem inversa faz o segundo UPDATE colidir com o primeiro
        // (23505) mesmo a transação terminando num estado final válido. Deferir a
        // checagem para o COMMIT resolve sem separar a troca de vigente em duas
        // chamadas a SaveChangesAsync. A invariante primária continua no handler, que
        // localiza e desmarca o vigente anterior na mesma transação — a constraint de
        // banco é defesa de última linha.

        builder.HasIndex(c => c.VersaoDoCalendario)
            .HasFilter("is_deleted = false")
            .HasDatabaseName("ix_calendarios_de_dias_uteis_versao_do_calendario");
    }
}

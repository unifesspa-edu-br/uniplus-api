namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via EF Core ModelBuilder.ApplyConfigurationsFromAssembly por reflection.")]
internal sealed class RecursoAcessibilidadeConfiguration
    : IEntityTypeConfiguration<RecursoAcessibilidade>
{
    private const int CodigoMaxLength = 50;
    private const int NomeMaxLength = TamanhosMaximosDoAtendimento.NomeDoRecurso;
    private const int DescricaoMaxLength = TamanhosMaximosDoAtendimento.Descricao;

    public void Configure(EntityTypeBuilder<RecursoAcessibilidade> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable(
            "recursos_de_acessibilidade",
            t =>
            {
                // Formato fechado do código (UPPER_SNAKE iniciando por letra) — defesa
                // em profundidade do invariante de domínio (CodigoRecursoAcessibilidade)
                // contra inserts crus. Case-sensitive, alinhado ao value object.
                t.HasCheckConstraint(
                    "ck_recursos_de_acessibilidade_codigo_formato",
                    $"codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");
            });

        builder.HasKey(r => r.Id);

        // Codigo é value object — persistido por valor como varchar via
        // CodigoRecursoAcessibilidadeValueConverter (reidratação fail-fast). O nome de
        // coluna snake_case vem da convenção global; o CHECK acima restringe o formato.
        builder.Property(r => r.Codigo)
            .HasConversion<CodigoRecursoAcessibilidadeValueConverter>()
            .HasMaxLength(CodigoMaxLength)
            .IsRequired();

        builder.Property(r => r.Nome).HasMaxLength(NomeMaxLength).IsRequired();
        builder.Property(r => r.Descricao).HasMaxLength(DescricaoMaxLength);

        // Auditoria (IAuditableEntity)
        builder.Property(r => r.CreatedBy).HasMaxLength(255);
        builder.Property(r => r.UpdatedBy).HasMaxLength(255);

        // Unicidade do código entre recursos vivos (índice parcial) — um recurso vivo
        // por código; soft-delete libera o slot para recriação.
        builder.HasIndex(r => r.Codigo)
            .IsUnique()
            .HasFilter("is_deleted = false")
            .HasDatabaseName(RestricoesDoBanco.RecursoDeAcessibilidadeCodigoAtivos);

        // Unicidade do nome entre recursos vivos (índice parcial) — um recurso vivo
        // por nome; soft-delete libera o slot para recriação.
        builder.HasIndex(r => r.Nome)
            .IsUnique()
            .HasFilter("is_deleted = false")
            .HasDatabaseName(RestricoesDoBanco.RecursoDeAcessibilidadeNomeAtivos);
    }
}

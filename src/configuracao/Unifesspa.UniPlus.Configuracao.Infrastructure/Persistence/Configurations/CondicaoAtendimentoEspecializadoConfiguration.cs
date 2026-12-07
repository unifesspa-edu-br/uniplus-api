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
internal sealed class CondicaoAtendimentoEspecializadoConfiguration
    : IEntityTypeConfiguration<CondicaoAtendimentoEspecializado>
{
    private const int CodigoMaxLength = 50;
    private const int NomeMaxLength = TamanhosMaximosDoAtendimento.NomeDaCondicao;
    private const int DescricaoMaxLength = TamanhosMaximosDoAtendimento.Descricao;

    public void Configure(EntityTypeBuilder<CondicaoAtendimentoEspecializado> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable(
            "condicoes_de_atendimento",
            t =>
            {
                // Formato fechado do código (UPPER_SNAKE iniciando por letra) — defesa
                // em profundidade do invariante de domínio (CodigoCondicao) contra
                // inserts crus. Case-sensitive, alinhado ao value object.
                t.HasCheckConstraint(
                    "ck_condicoes_de_atendimento_codigo_formato",
                    $"codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");
            });

        builder.HasKey(c => c.Id);

        // Codigo é value object — persistido por valor como varchar via
        // CodigoCondicaoValueConverter (reidratação fail-fast). O nome de coluna
        // snake_case vem da convenção global; o CHECK acima restringe o formato.
        builder.Property(c => c.Codigo)
            .HasConversion<CodigoCondicaoValueConverter>()
            .HasMaxLength(CodigoMaxLength)
            .IsRequired();

        builder.Property(c => c.Nome).HasMaxLength(NomeMaxLength).IsRequired();
        builder.Property(c => c.Descricao).HasMaxLength(DescricaoMaxLength);

        // Auditoria (IAuditableEntity)
        builder.Property(c => c.CreatedBy).HasMaxLength(255);
        builder.Property(c => c.UpdatedBy).HasMaxLength(255);

        // Unicidade do código entre condições vivas (índice parcial) — uma condição
        // viva por código; soft-delete libera o slot para recriação.
        builder.HasIndex(c => c.Codigo)
            .IsUnique()
            .HasFilter("is_deleted = false")
            .HasDatabaseName(RestricoesDoBanco.CondicaoDeAtendimentoCodigoAtivos);
    }
}

namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Converters;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via EF Core ModelBuilder.ApplyConfigurationsFromAssembly por reflection.")]
internal sealed class CategoriaDocumentoConfiguration : IEntityTypeConfiguration<CategoriaDocumento>
{
    private const int CodigoMaxLength = TamanhosMaximosDosDocumentos.CodigoDaCategoria;
    private const int NomeMaxLength = 200;
    private const int DescricaoMaxLength = 1000;

    public void Configure(EntityTypeBuilder<CategoriaDocumento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable(
            "categorias_de_documento",
            t =>
            {
                // Formato fechado do código (UPPER_SNAKE iniciando por letra) — defesa
                // em profundidade do invariante de domínio (CodigoCategoriaDocumento)
                // contra inserts crus. Case-sensitive, alinhado ao value object.
                t.HasCheckConstraint(
                    "ck_categorias_de_documento_codigo_formato",
                    $"codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");

                // Ordem de exibição é posição, não pode ser negativa — mesmo guarda do
                // agregado, aplicado também contra inserts crus.
                t.HasCheckConstraint(
                    "ck_categorias_de_documento_ordem_nao_negativa",
                    "ordem >= 0");
            });

        builder.HasKey(c => c.Id);

        // Codigo é value object — persistido por valor como varchar via
        // CodigoCategoriaDocumentoValueConverter (reidratação fail-fast). O nome de
        // coluna snake_case vem da convenção global; o CHECK acima restringe o formato.
        builder.Property(c => c.Codigo)
            .HasConversion<CodigoCategoriaDocumentoValueConverter>()
            .HasMaxLength(CodigoMaxLength)
            .IsRequired();

        builder.Property(c => c.Nome).HasMaxLength(NomeMaxLength).IsRequired();
        builder.Property(c => c.Descricao).HasMaxLength(DescricaoMaxLength);
        builder.Property(c => c.Ordem).IsRequired();

        // Auditoria (IAuditableEntity)
        builder.Property(c => c.CreatedBy).HasMaxLength(255);
        builder.Property(c => c.UpdatedBy).HasMaxLength(255);

        // Unicidade do código entre categorias vivas (índice parcial) — uma categoria
        // viva por código; soft-delete libera o slot para recriação.
        builder.HasIndex(c => c.Codigo)
            .IsUnique()
            .HasFilter("is_deleted = false")
            .HasDatabaseName(RestricoesDoBanco.CategoriaDeDocumentoCodigoAtivos);

        // Exibição do catálogo é sempre por (ordem, codigo) — a ordem sozinha não
        // desempata, e o código é a chave natural estável para o desempate.
        builder.HasIndex(c => new { c.Ordem, c.Codigo })
            .HasDatabaseName("ix_categorias_de_documento_ordem_codigo");

        builder.HasData(MaterializarSeed());
    }

    /// <summary>
    /// Projeta o seed (<see cref="CategoriaDocumentoSeed.Itens"/>) para linhas que o
    /// <c>HasData</c> congela como literais na migration inicial. O instante-âncora é fixo
    /// (as linhas não passam pelo <c>AuditableInterceptor</c>/<c>SoftDeleteInterceptor</c>);
    /// mudar o seed muda o modelo, e a migration inicial é gerada de novo.
    /// </summary>
    /// <remarks>
    /// O cadastro é administrado e semeado ao mesmo tempo, então as duas escritas
    /// disputam as mesmas linhas: editar um item desta lista faz o EF gerar um
    /// <c>UpdateData</c> que sobrescreve o que o administrador tiver mudado na
    /// categoria semeada. É trade-off aceito para que as dez existam desde a
    /// migração, sem ato operacional pós-deploy — o mesmo de
    /// <c>PrecedenciaFaseConfiguration</c>. Na prática, mudar a lista é ato
    /// deliberado e raro: acrescentar categoria é operação de tela.
    /// </remarks>
    private static IEnumerable<object> MaterializarSeed()
    {
        // Instante-âncora fixo do seed (HasData exige valor determinístico).
        DateTimeOffset seedCriadoEm = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        return CategoriaDocumentoSeed.Itens.Select(item => new
        {
            item.Id,
            Codigo = CodigoCategoriaDocumento.Criar(item.Codigo).Value!,
            item.Nome,
            Descricao = (string?)null,
            item.Ordem,
            CreatedAt = seedCriadoEm,
            IsDeleted = false,
        });
    }
}

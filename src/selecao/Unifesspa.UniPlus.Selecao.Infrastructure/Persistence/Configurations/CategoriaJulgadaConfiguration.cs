namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// Configuração EF Core de <see cref="CategoriaJulgada"/> — filha 0..* de
/// <see cref="BancaRequerida"/>. Os limites de comprimento espelham
/// o cadastro de origem e são verificados por <c>LimitesDoEnvelopeBatemComOSchemaTests</c>.
/// </summary>
public sealed class CategoriaJulgadaConfiguration : IEntityTypeConfiguration<CategoriaJulgada>
{
    private const int CodigoMaxLength = TamanhosMaximosDosDocumentos.CodigoDaCategoria;

    public void Configure(EntityTypeBuilder<CategoriaJulgada> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable("categorias_julgadas", tabela => tabela.HasComment("Categorias de documento julgadas por uma banca."));
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever().HasComment("Identificador da categoria julgada.");
        builder.Property(c => c.BancaRequeridaId).HasComment("Identificador da banca que julga a categoria.");

        builder.Property(c => c.CategoriaDocumentoOrigemId).IsRequired().HasComment("Identificador da categoria de documento de origem.");
        builder.Property(c => c.Codigo).HasMaxLength(CodigoMaxLength).IsRequired().HasComment("Código da categoria de documento.");
        builder.Property(c => c.Nome).HasMaxLength(200).IsRequired().HasComment("Nome da categoria de documento.");

        // A mesma categoria declarada uma única vez por banca. A rejeição no domínio é
        // check-then-act não-atômico, e esta constraint é a defesa atômica — mesmo padrão
        // de ux_publicacoes_previstas_da_fase_ato. A banca que continua declarada mantém a linha da categoria
        // de mesmo código, então nenhuma reposição reocupa o mesmo par.
        builder.HasIndex(c => new { c.BancaRequeridaId, c.Codigo })
            .IsUnique()
            .HasDatabaseName("ux_categorias_julgadas_codigo");
    }
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class LugarDaBancaConfiguration
{
    internal const string Descricao = "Indica se a banca foi declarada numa fase ou numa etapa.";

    internal static int ComprimentoMaximo() => CatalogoDe<LugarDaBanca>.Todos().Max(static declarado => declarado.Codigo.Length);

    internal static void ConfigurarLugarDaBanca<T>(this EntityTypeBuilder<T> builder, LugarDaBanca lugar) where T : class
    {
        builder.Property<string>("Lugar")
            .HasMaxLength(ComprimentoMaximo())
            .IsRequired()
            .HasComputedColumnSql($"'{lugar.Codigo()}'::character varying", stored: true)
            .HasComment(Descricao);
    }
}

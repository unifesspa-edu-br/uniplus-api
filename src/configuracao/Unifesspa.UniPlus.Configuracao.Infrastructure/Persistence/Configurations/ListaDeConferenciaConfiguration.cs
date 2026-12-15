namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

public sealed class ListaDeConferenciaConfiguration : IEntityTypeConfiguration<ListaDeConferencia>
{
    public void Configure(EntityTypeBuilder<ListaDeConferencia> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("listas_de_conferencia", "configuracao", tabela =>
        {
            tabela.HasComment("Listas de conferência do cadastro institucional.");
            tabela.HasCheckConstraint("ck_listas_de_conferencia_codigo", $"codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");
        });
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever().HasComment("Identificador da lista.");
        builder.Property(l => l.Codigo).HasMaxLength(ListaDeConferencia.CodigoMaxLength).IsRequired().HasComment("Código imutável da lista.");
        builder.HasIndex(l => l.Codigo).IsUnique().HasDatabaseName("ux_listas_de_conferencia_codigo");
        MapearDescritivo(builder);
        ItensDaListaDeConferenciaNoModelo.Configurar(builder);
    }

    private static void MapearDescritivo(EntityTypeBuilder<ListaDeConferencia> builder)
    {
        builder.Property(l => l.Nome).HasMaxLength(ListaDeConferencia.NomeMaxLength).IsRequired().HasComment("Nome da lista.");
        builder.Property(l => l.Descricao).HasMaxLength(ListaDeConferencia.DescricaoMaxLength).HasComment("Descrição da lista.");
        builder.Property(l => l.Ativo).IsRequired().HasComment("Indica se a lista está disponível.");
        builder.Property(l => l.CreatedAt).HasComment("Data e hora de criação da lista.");
        builder.Property(l => l.CreatedBy).HasMaxLength(255).HasComment("Identificação de quem criou a lista.");
        builder.Property(l => l.UpdatedAt).HasComment("Data e hora da última atualização da lista.");
        builder.Property(l => l.UpdatedBy).HasMaxLength(255).HasComment("Identificação de quem atualizou a lista.");
    }
}

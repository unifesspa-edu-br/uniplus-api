namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

public sealed class PedidoDeReenvioConfiguration : IEntityTypeConfiguration<PedidoDeReenvio>
{
    public void Configure(EntityTypeBuilder<PedidoDeReenvio> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("pedidos_de_reenvio", static tabela => tabela.HasComment(
            "Pedidos de reenvio entregues à pessoa na conclusão, um por formulário. Só recebe inclusão."));
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador do pedido.");
        ConfigurarVinculos(builder);
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<PedidoDeReenvio> builder)
    {
        builder.Property(p => p.ConclusaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Conclusão que entregou o pedido.");
        builder.HasOne<ConclusaoDaPreAnalise>().WithMany(c => c.Pedidos).HasForeignKey(p => p.ConclusaoId)
            .HasConstraintName("fk_pedidos_de_reenvio_conclusao").OnDelete(DeleteBehavior.Restrict);
        builder.Property(p => p.FormularioCodigo).HasMaxLength(CodigoDoFormulario.TamanhoMaximo).IsRequired()
            .HasComment("Formulário a reenviar.");
        builder.HasIndex(p => new { p.ConclusaoId, p.FormularioCodigo }).IsUnique()
            .HasDatabaseName("ux_pedidos_de_reenvio_conclusao_formulario");
        builder.Property(p => p.ComprovanteId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Último envio do formulário conferido, vazio se a pessoa nunca o enviou.");
        builder.HasOne<ComprovanteInscricao>().WithMany().HasForeignKey(p => p.ComprovanteId)
            .HasConstraintName("fk_pedidos_de_reenvio_comprovante").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.ComprovanteId).HasDatabaseName("ix_pedidos_de_reenvio_comprovante");
        builder.Navigation(p => p.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

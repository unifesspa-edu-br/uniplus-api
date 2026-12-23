namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ItemDoPedidoDeReenvioConfiguration : IEntityTypeConfiguration<ItemDoPedidoDeReenvio>
{
    public void Configure(EntityTypeBuilder<ItemDoPedidoDeReenvio> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarItem(builder);
        ConfigurarVinculo(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ItemDoPedidoDeReenvio> builder)
    {
        builder.ToTable("itens_do_pedido_de_reenvio", static tabela =>
        {
            tabela.HasComment("Documentos e dados que cada pedido manda reenviar. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_itens_do_pedido_de_reenvio_item", "num_nonnulls(exigencia_id, dado_codigo) = 1");
            tabela.HasCheckConstraint("ck_itens_do_pedido_de_reenvio_cifra", RestricaoDoTextoCifrado.NaoVazio("conteudo_cifrado"));
        });
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador do item pedido.");
        builder.Property(i => i.Conteudo).HasColumnName("conteudo_cifrado").HasColumnType("bytea").IsRequired()
            .HasConversion(conteudo => conteudo.ParaBytes(), bytes => ConteudoCifradoDoParecer.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("Motivo e explicação do pedido, guardados cifrados.");
        builder.Property(i => i.ResumoDoConferido).HasColumnType("bytea").IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("HMAC do id do item e do que a banca conferiu nele (arquivos ou resposta), para comparar com o reenvio.");
    }

    private static void ConfigurarItem(EntityTypeBuilder<ItemDoPedidoDeReenvio> builder)
    {
        builder.Property(i => i.ExigenciaId).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Exigência do documento pedido, da versão que o encaminhamento segue; vazio quando o item é um dado.");
        builder.Property(i => i.DadoCodigo).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Código do dado declarado pedido; vazio quando o item é um documento.");
        builder.Property(i => i.OcorrenciaId)
            .HasComment("Referência da pessoa da família no formulário, vazia quando o item é da própria pessoa candidata.");
    }

    private static void ConfigurarVinculo(EntityTypeBuilder<ItemDoPedidoDeReenvio> builder)
    {
        builder.Property(i => i.PedidoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Pedido a que o item pertence.");
        builder.HasOne<PedidoDeReenvio>().WithMany(p => p.Itens).HasForeignKey(i => i.PedidoId)
            .HasConstraintName("fk_itens_do_pedido_de_reenvio_pedido").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => new { i.PedidoId, i.ExigenciaId, i.DadoCodigo, i.OcorrenciaId }).IsUnique().AreNullsDistinct(false)
            .HasDatabaseName("ux_itens_do_pedido_de_reenvio_item");
    }
}

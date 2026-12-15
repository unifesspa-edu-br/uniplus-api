namespace Unifesspa.UniPlus.Infrastructure.Core.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

internal sealed class PedidoDeEmailConfiguration : IEntityTypeConfiguration<PedidoDeEmail>
{
    public void Configure(EntityTypeBuilder<PedidoDeEmail> builder)
    {
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("pedidos_de_email");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever().HasComment("Referência opaca do pedido de e-mail.")
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal);
        builder.Property(p => p.Finalidade).HasMaxLength(120).IsRequired().HasComment("Finalidade do envio.");
        builder.Property(p => p.Situacao).HasComment("Situação do pedido de envio.");
        builder.Property(p => p.CriadoEm).HasComment("Instante de criação do pedido.");
        builder.Property(p => p.AtualizadoEm).HasComment("Instante da última alteração do pedido.");
        builder.Property(p => p.AceitoEm).HasComment("Instante do aceite pelo servidor de e-mail.");
        builder.Property(p => p.FalhouEm).HasComment("Instante da falha definitiva do envio.");
        builder.Property(p => p.IncertoEm).HasComment("Instante em que o aceite ficou incerto.");
        builder.Property(p => p.EnvioIniciadoEm).HasComment("Instante em que o envio ao relay foi iniciado.");
        builder.Property(p => p.ReservadoAte).HasComment("Limite da reserva para entrega.");
        builder.Property(p => p.Tentativas).HasComment("Quantidade de tentativas de entrega.");
        builder.Property(p => p.ConteudoCifrado).HasComment("Conteúdo cifrado do pedido, removido após o aceite ou o prazo de guarda.")
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel);
        builder.HasIndex(p => new { p.Situacao, p.AtualizadoEm }).HasDatabaseName("ix_pedidos_de_email_situacao_atualizado_em");
    }
}

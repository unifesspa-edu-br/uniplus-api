namespace Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>Configuração EF Core do aceite do termo de confidencialidade.</summary>
public sealed class AceiteDoTermoDeConfidencialidadeConfiguration : IEntityTypeConfiguration<AceiteDoTermoDeConfidencialidade>
{
    private const int IdentidadeMaxLength = 255;

    public void Configure(EntityTypeBuilder<AceiteDoTermoDeConfidencialidade> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);

        builder.ToTable("aceites_do_termo", t => t.HasCheckConstraint(
            "ck_aceites_do_termo_origem", "(pedido_id IS NULL) = (cardinality(concessoes_cobertas) > 0)"));
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Numero).IsRequired();
        builder.Property(a => a.Resumo).HasMaxLength(ConteudoDoTermo.ResumoLength).IsFixedLength().IsRequired();
        builder.Property(a => a.PessoaEmissor).HasMaxLength(IdentidadeMaxLength).IsRequired();
        builder.Property(a => a.PessoaContaId).HasMaxLength(IdentidadeMaxLength).IsRequired();
        builder.Property(a => a.PessoaNome).HasMaxLength(NomeDeExibicao.MaxLength);
        builder.Property(a => a.AceitoEm).IsRequired();
        builder.PrimitiveCollection(a => a.ConcessoesCobertas)
            .HasColumnName("concessoes_cobertas").HasColumnType("uuid[]").HasDefaultValueSql("'{}'::uuid[]").IsRequired();
        builder.Ignore(a => a.Pessoa);

        builder.Property(a => a.VersaoDoTermoDeConfidencialidadeId).HasColumnName("versao_do_termo_id");

        builder.HasOne<VersaoDoTermoDeConfidencialidade>()
            .WithMany()
            .HasForeignKey(a => a.VersaoDoTermoDeConfidencialidadeId)
            .HasConstraintName("fk_aceites_do_termo_versao_do_termo_versao_do_termo_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.PedidoId).IsUnique().HasFilter("pedido_id IS NOT NULL").HasDatabaseName("ux_aceites_do_termo_pedido");
        builder.HasIndex(a => new { a.PessoaEmissor, a.PessoaContaId, a.Numero }).HasDatabaseName("ix_aceites_do_termo_pessoa_numero");
        builder.HasIndex(a => new { a.VersaoDoTermoDeConfidencialidadeId, a.PessoaEmissor, a.PessoaContaId })
            .IsUnique().HasFilter("pedido_id IS NULL").HasDatabaseName("ux_aceites_do_termo_uso");
    }
}

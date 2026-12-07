namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

public sealed class ModeloDeDocumentoConfiguration : IEntityTypeConfiguration<ModeloDeDocumento>
{
    public void Configure(EntityTypeBuilder<ModeloDeDocumento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("modelos_documento", t =>
        {
            t.HasComment("Modelos de documento do cadastro institucional.");
            t.HasCheckConstraint("ck_modelos_documento_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDoModeloDeDocumento>()})");
        });
        ConfigurarColunas(builder);
        ConfigurarRelacionamentos(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<ModeloDeDocumento> builder)
    {
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever().HasComment("Identificador do modelo.");
        builder.Property(m => m.Nome).HasMaxLength(LimitesDoModeloDeDocumento.TamanhoMaximoDoNome).IsRequired().ClassificaComo(ClassificacaoDeProtecao.Publico).HasComment("Nome do modelo.");
        builder.Property(m => m.Descricao).HasMaxLength(1000).ClassificaComo(ClassificacaoDeProtecao.Publico).HasComment("Descrição do modelo.");
        builder.Property(m => m.TipoDeDocumentoId).HasColumnName("tipo_documento_id").HasComment("Identificador do tipo de documento.");
        builder.Property(m => m.Situacao).HasMaxLength(10).IsRequired().HasComment("Situação do modelo. Códigos: ATIVO, INATIVO.");
        builder.Property<uint>("Version").IsRowVersion();
        builder.Property(m => m.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(m => m.UpdatedAt).HasComment("Data e hora da última atualização.");
        builder.Property(m => m.CreatedBy).HasMaxLength(255).HasComment("Identificação de quem criou o modelo.");
        builder.Property(m => m.UpdatedBy).HasMaxLength(255).HasComment("Identificação de quem atualizou o modelo.");
    }

    private static void ConfigurarRelacionamentos(EntityTypeBuilder<ModeloDeDocumento> builder)
    {
        builder.HasOne<TipoDocumento>().WithMany().HasForeignKey(m => m.TipoDeDocumentoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(m => m.Arquivos).WithOne().HasForeignKey(a => a.ModeloDeDocumentoId).HasConstraintName("fk_arquivos_modelo_documento_modelo_de_documento").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(m => m.Arquivos).HasField("_arquivos").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(m => m.TipoDeDocumentoId).HasDatabaseName("ix_modelos_documento_tipo");
    }
}

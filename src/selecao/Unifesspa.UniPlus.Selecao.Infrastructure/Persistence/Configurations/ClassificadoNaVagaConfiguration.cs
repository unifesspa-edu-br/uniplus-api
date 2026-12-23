namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
/// <summary>Configuração EF Core das vagas ocupadas, num cálculo registrado.</summary>
public sealed class ClassificadoNaVagaConfiguration : IEntityTypeConfiguration<ClassificadoNaVaga>
{
    public void Configure(EntityTypeBuilder<ClassificadoNaVaga> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("classificados_nas_vagas", tabela =>
        {
            tabela.HasComment("As vagas ocupadas em um cálculo da classificação, no máximo uma por inscrição. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_classificados_nas_vagas_ordem", "ordem_do_preenchimento >= 1");
        });
        builder.HasKey(v => new { v.CalculoId, v.InscricaoId }).HasName("pk_classificados_nas_vagas");
        builder.Property(v => v.CalculoId).HasComment("Cálculo da classificação.");
        builder.Property(v => v.InscricaoId).HasComment("Inscrição que ocupou a vaga.");
        builder.Property(v => v.OfertaCursoOrigemId).HasComment("Oferta de curso da vaga.");
        builder.Property(v => v.ModalidadeDaVaga).MapearModalidadeDaPessoa("Modalidade a que a vaga pertence no quadro de vagas.");
        builder.Property(v => v.ModalidadeUtilizada).MapearModalidadeDaPessoa(
            "Modalidade pela qual a pessoa ocupou a vaga; difere da modalidade da vaga quando ela foi remanejada.");
        builder.Property(v => v.OrdemDoPreenchimento).HasComment("Ordem em que a vaga foi preenchida na oferta, a partir de 1.");
        builder.HasIndex(v => new { v.CalculoId, v.OfertaCursoOrigemId, v.OrdemDoPreenchimento }).IsUnique()
            .HasDatabaseName("ux_classificados_nas_vagas_ordem");
        // A chave primária já impede a repetição: o índice só serve à conferência da chave estrangeira.
        builder.HasIndex(v => new { v.CalculoId, v.InscricaoId, v.OfertaCursoOrigemId }).IsUnique(false)
            .HasDatabaseName("ix_classificados_nas_vagas_participacao");
        ConfigurarModalidadesDaOferta(builder);
    }

    // As duas modalidades têm de estar entre as da oferta no mesmo cálculo.
    private static void ConfigurarModalidadesDaOferta(EntityTypeBuilder<ClassificadoNaVaga> builder)
    {
        builder.HasOne<VagasDaOfertaNoCalculo>().WithMany().HasForeignKey(v => new { v.CalculoId, v.OfertaCursoOrigemId, v.ModalidadeDaVaga })
            .HasConstraintName("fk_classificados_nas_vagas_vaga").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(v => new { v.CalculoId, v.OfertaCursoOrigemId, v.ModalidadeDaVaga }).HasDatabaseName("ix_classificados_nas_vagas_vaga");
        builder.HasOne<VagasDaOfertaNoCalculo>().WithMany().HasForeignKey(v => new { v.CalculoId, v.OfertaCursoOrigemId, v.ModalidadeUtilizada })
            .HasConstraintName("fk_classificados_nas_vagas_utilizada").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(v => new { v.CalculoId, v.OfertaCursoOrigemId, v.ModalidadeUtilizada }).HasDatabaseName("ix_classificados_nas_vagas_utilizada");
    }
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>Configuração EF Core do que um cálculo registrado concluiu sobre cada inscrição.</summary>
public sealed class InscricaoNoCalculoConfiguration : IEntityTypeConfiguration<InscricaoNoCalculo>
{
    private const int TamanhoDoSentido = 15;
    private const int TamanhoDoResumo = 64;

    public void Configure(EntityTypeBuilder<InscricaoNoCalculo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarChaveEVinculos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<InscricaoNoCalculo> builder) =>
        builder.ToTable("inscricoes_no_calculo", tabela =>
        {
            tabela.HasComment("O que um cálculo da classificação concluiu sobre cada inscrição, juntando as ofertas de curso que ela escolheu. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_inscricoes_no_calculo_sentido", $"sentido IN ({SqlDosCodigosDeContrato.Lista<SentidoDoMotivo>()})");
            tabela.HasCheckConstraint("ck_inscricoes_no_calculo_resumo", "resumo_da_situacao ~ '^[0-9a-f]{64}$'");
            tabela.HasCheckConstraint("ck_inscricoes_no_calculo_vaga",
                $"NOT tem_vaga OR sentido = {SqlDosCodigosDeContrato.Literal(SentidoDoMotivo.Favoravel)}");
        });

    private static void ConfigurarColunas(EntityTypeBuilder<InscricaoNoCalculo> builder)
    {
        builder.Property(i => i.CalculoId).HasComment("Cálculo da classificação.");
        builder.Property(i => i.InscricaoId).HasComment("Inscrição que participa de alguma oferta de curso.");
        builder.Property(i => i.Sentido).HasMaxLength(TamanhoDoSentido)
            .HasComment("Desfavorável só para quem foi eliminado em todas as ofertas de curso em que participa.");
        builder.Property(i => i.ResumoDaSituacao).HasMaxLength(TamanhoDoResumo).IsRequired()
            .HasComment("SHA-256, em hexadecimal, da situação da inscrição; igual em dois cálculos em que ela não mudou.");
        builder.Property(i => i.TemVaga).HasComment("Se a inscrição ocupou vaga em alguma oferta de curso.");
    }

    private static void ConfigurarChaveEVinculos(EntityTypeBuilder<InscricaoNoCalculo> builder)
    {
        builder.HasKey(i => new { i.CalculoId, i.InscricaoId }).HasName("pk_inscricoes_no_calculo");
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(i => i.InscricaoId)
            .HasConstraintName("fk_inscricoes_no_calculo_inscricao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => i.InscricaoId).HasDatabaseName("ix_inscricoes_no_calculo_inscricao");
    }
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Globalization;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Configuração EF Core dos lançamentos de nota: uma linha por área do ENEM de cada inscrito do
/// lote. Sem cifra, sem nome, sem CPF e sem data (ADR-0149).
/// </summary>
internal sealed class LancamentoDeNotaConfiguration : IEntityTypeConfiguration<LancamentoDeNota>
{
    private const int ItemMaxLength = 40;
    internal const int PrecisaoDaNota = 8;
    internal const int EscalaDaNota = 4;

    public void Configure(EntityTypeBuilder<LancamentoDeNota> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);

        builder.ToTable("lancamentos_de_nota", t =>
        {
            t.HasComment("Uma nota de uma inscrição em uma área do ENEM, com sua situação. Os registros não são alterados ou excluídos.");
            t.HasCheckConstraint("ck_lancamentos_de_nota_nota", $"nota BETWEEN 0 AND {EscalaDaNotaDoEnem.Maxima.ToString(CultureInfo.InvariantCulture)}");
            t.HasCheckConstraint("ck_lancamentos_de_nota_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDaProvaNoEnem>()})");
            t.HasCheckConstraint("ck_lancamentos_de_nota_tipo_de_origem", $"tipo_de_origem IN ({SqlDosCodigosDeContrato.Lista<TipoDeOrigemDoLancamento>()})");
        });

        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever().HasComment("Identificador do lançamento da nota.");

        builder.Property(l => l.TipoDeOrigem).HasMaxLength(20).IsRequired().HasComment("Tipo de origem do lançamento.");
        builder.Property(l => l.InscricaoId).IsRequired().HasComment("Identificador da inscrição à qual pertence a nota.");
        builder.Property(l => l.EtapaProcessoId)
            .IsRequired()
            .HasComment("Identificador da etapa à qual pertence a nota.");

        builder.Property(l => l.ItemCodigo)
            .HasMaxLength(ItemMaxLength)
            .IsRequired()
            .HasComment("Área do ENEM.");

        builder.Property(l => l.Nota)
            .HasPrecision(PrecisaoDaNota, EscalaDaNota)
            .IsRequired()
            .HasComment("Nota da área do ENEM, de zero a mil, com até quatro casas decimais.");

        builder.Property(l => l.Situacao)
            .HasMaxLength(8)
            .IsRequired()
            .HasComment("Situação da prova no ENEM.");

        builder.HasAlternateKey(l => new { l.Id, l.TipoDeOrigem, l.InscricaoId, l.EtapaProcessoId, l.ItemCodigo })
            .HasName("ak_lancamentos_de_nota_origem");

        builder.HasIndex(l => new { l.InscricaoId, l.EtapaProcessoId })
            .HasDatabaseName("ix_lancamentos_de_nota_inscricao_etapa");
    }

}

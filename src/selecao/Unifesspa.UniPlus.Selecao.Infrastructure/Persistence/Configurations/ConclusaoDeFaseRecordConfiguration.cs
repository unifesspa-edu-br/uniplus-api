namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class ConclusaoDeFaseRecordConfiguration : IEntityTypeConfiguration<ConclusaoDeFaseRecord>
{
    public void Configure(EntityTypeBuilder<ConclusaoDeFaseRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        builder.ToTable("conclusoes_de_fase", tabela =>
        {
            tabela.HasComment("Conclusão de uma fase pela inscrição.");
            tabela.HasCheckConstraint("ck_conclusoes_de_fase_origem", $"origem IN ({SqlDosCodigosDeContrato.Lista<OrigemDaConclusaoDeFase>()})");
        });
        ConfigurarColunas(builder);
        ConfigurarRelacionamentos(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<ConclusaoDeFaseRecord> builder)
    {
        builder.HasKey(x => new { x.InscricaoId, x.FaseChave });
        builder.Property(x => x.InscricaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador da inscrição.");
        builder.Property(x => x.FaseChave).HasConversion<ChaveLocalValueConverter>().HasMaxLength(ChaveLocal.ComprimentoMaximo)
            .IsRequired().ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Chave da fase concluída.");
        builder.Property(x => x.VersaoConfiguracaoId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Identificador da versão da configuração.");
        builder.Property(x => x.ConcluidaEm).HasComment("Data e hora da conclusão.");
        builder.Property(x => x.Origem).HasMaxLength(11).HasComment("Origem da conclusão.");
    }

    private static void ConfigurarRelacionamentos(EntityTypeBuilder<ConclusaoDeFaseRecord> builder)
    {
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(x => x.InscricaoId).HasConstraintName("fk_conclusoes_de_fase_inscricao").OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(x => x.VersaoConfiguracaoId).HasConstraintName("fk_conclusoes_de_fase_versao_configuracao").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.VersaoConfiguracaoId);
    }
}

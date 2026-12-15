namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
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
            tabela.HasComment("Registra a primeira conclusão de cada fase por inscrição, mantida nas retificações.");
            tabela.HasCheckConstraint("ck_conclusoes_de_fase_origem", $"origem IN ({SqlDosCodigosDeContrato.Lista<OrigemDaConclusaoDeFase>()})");
        });
        ConfigurarColunas(builder);
        ConfigurarRelacionamentos(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<ConclusaoDeFaseRecord> builder)
    {
        builder.HasKey(x => new { x.InscricaoId, x.FaseChave }).HasName(IConclusoesDeFase.NomeDaChavePrimaria);
        builder.Property(x => x.InscricaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Inscrição que concluiu a fase.");
        builder.Property(x => x.FaseChave).HasConversion<ChaveLocalValueConverter>().HasMaxLength(ChaveLocal.ComprimentoMaximo)
            .IsRequired().ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nome-chave da fase no documento de configuração.");
        builder.Property(x => x.VersaoConfiguracaoId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Versão da configuração do processo que valia quando a fase foi concluída.");
        builder.Property(x => x.ConcluidaEm).HasComment("Data e hora em que a inscrição concluiu a fase pela primeira vez.");
        builder.Property(x => x.Origem).HasMaxLength(11).HasComment("Indica se a conclusão ocorreu no envio ou em uma retificação.");
    }

    private static void ConfigurarRelacionamentos(EntityTypeBuilder<ConclusaoDeFaseRecord> builder)
    {
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(x => x.InscricaoId).HasConstraintName("fk_conclusoes_de_fase_inscricao").OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(x => x.VersaoConfiguracaoId).HasConstraintName("fk_conclusoes_de_fase_versao_configuracao").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.VersaoConfiguracaoId);
    }
}

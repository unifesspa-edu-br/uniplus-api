namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Mapeamento de <see cref="ProdutoDaEtapa"/> — filha de <see cref="EtapaProcesso"/>, no
/// mesmo desenho de <see cref="ProdutoDaFaseConfiguration"/> um nível abaixo.
/// </summary>
public sealed class ProdutoDaEtapaConfiguration : IEntityTypeConfiguration<ProdutoDaEtapa>
{
    private const int AtoCodigoMaxLength = 60;

    public void Configure(EntityTypeBuilder<ProdutoDaEtapa> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable("publicacoes_previstas_da_etapa", tabela =>
        {
            tabela.HasComment("Publicações previstas para uma etapa de avaliação.");
            tabela.HasCheckConstraint("ck_publicacoes_previstas_da_etapa_papel", $"papel IS NULL OR papel IN ({SqlDosCodigosDeContrato.Lista<PapelDaPublicacaoPrevista>()})");
            tabela.HasCheckConstraint("ck_publicacoes_previstas_da_etapa_banca_resolvida", "banca_responsavel_id IS NULL OR banca_responsavel_chave IS NOT NULL");
        });
        builder.Property(p => p.EtapaProcessoId).HasComment("Identificador do registro ao qual esta configuração pertence.");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasComment("Identificador do registro.").ValueGeneratedNever();

        builder.Property(p => p.AtoCodigo).HasComment("Código do ato previsto para publicação.").HasMaxLength(AtoCodigoMaxLength).IsRequired();
        builder.Property(p => p.BancaResponsavelChave).HasMaxLength(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.ComprimentoMaximo).HasComment("Nome-chave da banca responsável, escrito no documento de configuração.");
        builder.Property(p => p.BancaResponsavelId).HasComment("Banca responsável pela publicação, quando cadastrada no processo.");
        builder.Property(p => p.Papel).HasMaxLength(TamanhoDoCodigoDeContrato.Maximo).HasComment("Papel da publicação no resultado, quando aplicável.");

        builder.Navigation(p => p.BancasQuePublicam).HasField("_bancasQuePublicam").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(p => p.BancaResponsavelId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_publicacoes_previstas_da_etapa_banca");
        builder.HasIndex(p => p.BancaResponsavelId).HasDatabaseName("ix_publicacoes_previstas_da_etapa_banca_responsavel");

        // O par ato + papel uma única vez por etapa, pela mesma razão dos produtos da fase:
        // a matéria é uma, o papel é que distingue a publicação que abre o ciclo recursal da
        // que o encerra. A rejeição no domínio é check-then-act, e esta constraint é a
        // defesa atômica; `AreNullsDistinct(false)` alcança o papel nulo dos atos que não
        // são resultado.
        builder.HasIndex(p => new { p.EtapaProcessoId, p.AtoCodigo, p.Papel })
            .IsUnique()
            .AreNullsDistinct(false)
            .HasDatabaseName("ux_publicacoes_previstas_da_etapa_ato");
    }
}

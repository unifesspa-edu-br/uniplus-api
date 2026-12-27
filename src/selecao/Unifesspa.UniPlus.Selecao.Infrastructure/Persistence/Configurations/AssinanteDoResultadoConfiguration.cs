namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Configuração EF Core dos assinantes dos documentos do resultado.</summary>
public sealed class AssinanteDoResultadoConfiguration : IEntityTypeConfiguration<AssinanteDoResultado>
{
    private const int TamanhoDaConta = 255;
    private const int TamanhoDoNome = 200;
    private const int TamanhoDaCausa = 30;

    public void Configure(EntityTypeBuilder<AssinanteDoResultado> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        builder.HasIndex(a => new { a.DocumentoDoResultadoId, a.Posicao }).IsUnique()
            .HasDatabaseName("ux_assinantes_do_resultado_documento_posicao");
    }

    private static void ConfigurarTabela(EntityTypeBuilder<AssinanteDoResultado> builder) =>
        builder.ToTable("assinantes_do_resultado", tabela =>
        {
            tabela.HasComment("Lista de assinantes da fase como valeu no pedido de cada documento do resultado: quem assina ou por que ficou de fora. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_assinantes_do_resultado_posicao", "posicao >= 1");
            tabela.HasCheckConstraint("ck_assinantes_do_resultado_causa", $"causa IN ({SqlDosCodigosDeContrato.Lista<CausaDoAssinantePulado>()})");
            tabela.HasCheckConstraint("ck_assinantes_do_resultado_pessoa_ou_causa",
                "(codigo_da_conta IS NOT NULL) = (causa IS NULL) AND (nome IS NOT NULL) = (causa IS NULL)");
        });

    private static void ConfigurarColunas(EntityTypeBuilder<AssinanteDoResultado> builder)
    {
        builder.HasKey(a => a.Id).HasName("pk_assinantes_do_resultado");
        builder.Property(a => a.Id).ValueGeneratedNever().HasComment("Identificador do registro.");
        builder.Property(a => a.DocumentoDoResultadoId).HasComment("Documento do resultado a que a lista pertence.");
        builder.Property(a => a.Posicao).HasComment("Posição na lista de assinantes da fase, a partir de 1.");
        builder.Property(a => a.CodigoDaConta).HasMaxLength(TamanhoDaConta)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta de quem assina; vazia quando a pessoa ficou de fora.");
        builder.Property(a => a.Nome).HasMaxLength(TamanhoDoNome)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nome de quem assina, no momento do pedido; vazio quando a pessoa ficou de fora.");
        // A causa diz algo sobre a pessoa da posição, que a lista publicada identifica: por isso é dado pessoal.
        builder.Property(a => a.Causa).HasMaxLength(TamanhoDaCausa)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Por que a pessoa ficou de fora do documento; vazia quando ela assina.");
    }
}

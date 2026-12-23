namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Configuração EF Core dos pareceres da banca sobre a classificação.</summary>
public sealed class ParecerDaClassificacaoConfiguration : IEntityTypeConfiguration<ParecerDaClassificacao>
{
    private const int TamanhoDoSentido = 15;
    private const int TamanhoDaAutoria = 255;

    public void Configure(EntityTypeBuilder<ParecerDaClassificacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarOrigem(builder);
        ConfigurarParecer(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculosDoProcesso(builder);
        ConfigurarVinculosDoCalculo(builder);
        ConfigurarSubstituicao(builder);
        ConfigurarIndices(builder);
        ConfigurarIndicesDosVinculos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ParecerDaClassificacao> builder) =>
        builder.ToTable("pareceres_da_classificacao", tabela =>
        {
            tabela.HasComment("Pareceres da banca sobre o resultado de cada inscrição num cálculo da classificação. Só recebe linhas: um parecer novo substitui o anterior.");
            tabela.HasCheckConstraint("ck_pareceres_da_classificacao_ciclo", "ciclo_do_item >= 1");
            tabela.HasCheckConstraint("ck_pareceres_da_classificacao_sentido", $"sentido IN ({SqlDosCodigosDeContrato.Lista<SentidoDoMotivo>()})");
            tabela.HasCheckConstraint("ck_pareceres_da_classificacao_texto",
                $"sentido = {SqlDosCodigosDeContrato.Literal(SentidoDoMotivo.Desfavoravel)} OR texto_complementar_cifrado IS NULL");
            tabela.HasCheckConstraint("ck_pareceres_da_classificacao_cifra", RestricaoDoTextoCifrado.Tamanho("texto_complementar_cifrado"));
            tabela.HasCheckConstraint("ck_pareceres_da_classificacao_substitui", "substitui_id <> id");
        });

    private static void ConfigurarOrigem(EntityTypeBuilder<ParecerDaClassificacao> builder)
    {
        builder.HasKey(p => p.Id).HasName("pk_pareceres_da_classificacao");
        builder.Property(p => p.Id).ValueGeneratedNever().HasComment("Identificador do parecer.");
        builder.Property(p => p.ProcessoSeletivoId).HasComment("Processo seletivo do parecer.");
        builder.Property(p => p.VersaoConfiguracaoId).HasComment("Versão publicada da configuração que o cálculo leu, a que os itens do edital se referem.");
        builder.Property(p => p.BancaId).HasComment("Banca que deu o parecer.");
        builder.Property(p => p.CalculoId).HasComment("Cálculo da classificação sobre o qual o parecer foi dado.");
        builder.Property(p => p.ItemDoEdital).HasMaxLength(IdentidadeDoItemDoEdital.ChaveMaxLength).IsRequired()
            .HasComment("Chave do item do edital que publicará o resultado, a mesma do cálculo.");
        builder.Property(p => p.CicloDoItem).HasComment("Ciclo de divulgação do item do edital, a partir de 1.");
        builder.Property(p => p.SubstituiId).HasComment("Parecer anterior da mesma inscrição, no mesmo item e ciclo; nulo no primeiro.");
    }

    private static void ConfigurarParecer(EntityTypeBuilder<ParecerDaClassificacao> builder)
    {
        builder.Property(p => p.InscricaoId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Inscrição avaliada.");
        builder.Property(p => p.Sentido).HasMaxLength(TamanhoDoSentido).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasComment("Sentido do parecer, que vem do cálculo: desfavorável só para quem foi eliminado em todas as ofertas de curso em que participa.");
        builder.Property(p => p.MotivoId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Motivo do cadastro escolhido no parecer.");
        builder.Property(p => p.TextoComplementar).HasColumnName("texto_complementar_cifrado")
            .HasConversion(v => v!.ParaBytes(), v => TextoSensivelCifrado.Reidratar(v))
            .HasColumnType("bytea").ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Texto complementar do parecer desfavorável, guardado cifrado.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<ParecerDaClassificacao> builder)
    {
        builder.Property(p => p.DecididoPorConta).HasMaxLength(TamanhoDaAutoria).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta do integrante da banca que assinou o parecer.");
        builder.Property(p => p.DecididoPorNome).HasMaxLength(TamanhoDaAutoria)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nome de quem assinou, no momento do parecer.");
        builder.Property(p => p.DecididoEm).HasComment("Instante do parecer.");
    }

    private static void ConfigurarVinculosDoProcesso(EntityTypeBuilder<ParecerDaClassificacao> builder)
    {
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(p => p.ProcessoSeletivoId)
            .HasConstraintName("fk_pareceres_da_classificacao_processo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(p => new { p.VersaoConfiguracaoId, p.ProcessoSeletivoId })
            .HasPrincipalKey(v => new { v.Id, v.ProcessoSeletivoId })
            .HasConstraintName("fk_pareceres_da_classificacao_versao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(p => new { p.BancaId, p.ProcessoSeletivoId })
            .HasPrincipalKey(b => new { b.Id, b.ProcessoSeletivoId })
            .HasConstraintName("fk_pareceres_da_classificacao_banca").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MotivoDeDecisao>().WithMany().HasForeignKey(p => p.MotivoId)
            .HasConstraintName("fk_pareceres_da_classificacao_motivo").OnDelete(DeleteBehavior.Restrict);
    }

    // A inscrição é conferida pela linha dela no cálculo, que já aponta para a inscrição.
    private static void ConfigurarVinculosDoCalculo(EntityTypeBuilder<ParecerDaClassificacao> builder)
    {
        builder.HasOne<CalculoDaClassificacao>().WithMany()
            .HasForeignKey(p => new { p.CalculoId, p.ProcessoSeletivoId, p.ItemDoEdital, p.CicloDoItem })
            .HasPrincipalKey(c => new { c.Id, c.ProcessoSeletivoId, c.ItemDoEdital, c.CicloDoItem })
            .HasConstraintName("fk_pareceres_da_classificacao_calculo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InscricaoNoCalculo>().WithMany().HasForeignKey(p => new { p.CalculoId, p.InscricaoId })
            .HasConstraintName("fk_pareceres_da_classificacao_inscricao").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.ItensDescumpridos).WithOne().HasForeignKey(i => i.ParecerId)
            .HasConstraintName("fk_itens_descumpridos_do_parecer_parecer").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(p => p.ItensDescumpridos).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarSubstituicao(EntityTypeBuilder<ParecerDaClassificacao> builder)
    {
        builder.HasAlternateKey(p => new { p.Id, p.InscricaoId, p.ItemDoEdital, p.CicloDoItem })
            .HasName("uq_pareceres_da_classificacao_ocorrencia");
        builder.HasOne<ParecerDaClassificacao>().WithMany()
            .HasForeignKey(p => new { p.SubstituiId, p.InscricaoId, p.ItemDoEdital, p.CicloDoItem })
            .HasPrincipalKey(p => new { p.Id, p.InscricaoId, p.ItemDoEdital, p.CicloDoItem })
            .HasConstraintName("fk_pareceres_da_classificacao_anterior").OnDelete(DeleteBehavior.Restrict);
    }

    // Os dois únicos deixam uma só sequência por inscrição, item e ciclo: um primeiro parecer, e cada um substituído no máximo uma vez.
    private static void ConfigurarIndices(EntityTypeBuilder<ParecerDaClassificacao> builder)
    {
        builder.HasIndex(p => new { p.InscricaoId, p.ItemDoEdital, p.CicloDoItem }).IsUnique()
            .HasFilter("substitui_id IS NULL").HasDatabaseName("ux_pareceres_da_classificacao_primeiro");
        builder.HasIndex(p => p.SubstituiId).IsUnique().HasFilter("substitui_id IS NOT NULL")
            .HasDatabaseName("ux_pareceres_da_classificacao_substitui");
        builder.HasIndex(p => new { p.ProcessoSeletivoId, p.ItemDoEdital, p.CicloDoItem })
            .HasDatabaseName("ix_pareceres_da_classificacao_processo_item_ciclo");
        builder.HasIndex(p => p.InscricaoId).HasDatabaseName("ix_pareceres_da_classificacao_inscricao");
        builder.HasIndex(p => new { p.CalculoId, p.InscricaoId }).HasDatabaseName("ix_pareceres_da_classificacao_calculo_inscricao");
    }

    private static void ConfigurarIndicesDosVinculos(EntityTypeBuilder<ParecerDaClassificacao> builder)
    {
        builder.HasIndex(p => new { p.VersaoConfiguracaoId, p.ProcessoSeletivoId }).HasDatabaseName("ix_pareceres_da_classificacao_versao");
        builder.HasIndex(p => new { p.BancaId, p.ProcessoSeletivoId }).HasDatabaseName("ix_pareceres_da_classificacao_banca");
        builder.HasIndex(p => p.MotivoId).HasDatabaseName("ix_pareceres_da_classificacao_motivo");
        builder.HasIndex(p => new { p.CalculoId, p.ProcessoSeletivoId, p.ItemDoEdital, p.CicloDoItem })
            .HasDatabaseName("ix_pareceres_da_classificacao_calculo_item");
        builder.HasIndex(p => new { p.SubstituiId, p.InscricaoId, p.ItemDoEdital, p.CicloDoItem })
            .HasDatabaseName("ix_pareceres_da_classificacao_anterior");
    }
}

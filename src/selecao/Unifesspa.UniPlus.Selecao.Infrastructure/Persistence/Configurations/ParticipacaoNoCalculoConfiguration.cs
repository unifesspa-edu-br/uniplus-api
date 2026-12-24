namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
/// <summary>Configuração EF Core das participações em cada oferta, num cálculo registrado.</summary>
public sealed class ParticipacaoNoCalculoConfiguration : IEntityTypeConfiguration<ParticipacaoNoCalculo>
{
    private const int TamanhoDaSituacao = 15;

    private static readonly string Classificavel = SqlDosCodigosDeContrato.Literal(SituacaoDaParticipacao.Classificavel);
    private static readonly string Eliminada = SqlDosCodigosDeContrato.Literal(SituacaoDaParticipacao.Eliminada);
    private static readonly string PorAreaDoEnem = SqlDosCodigosDeContrato.Literal(RegraDeDesempate.MaiorNotaPorAreaDoEnem);

    public void Configure(EntityTypeBuilder<ParticipacaoNoCalculo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarIdentificacao(builder);
        ConfigurarNotaEPosicao(builder);
        builder.OwnsOne(p => p.Desempate, ConfigurarDesempate);
        ConfigurarPartes(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ParticipacaoNoCalculo> builder) =>
        builder.ToTable("participacoes_na_classificacao", tabela =>
        {
            tabela.HasComment("O resultado de cada inscrição em cada oferta de curso que escolheu, em um cálculo da classificação. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_participacoes_na_classificacao_opcao", "numero_da_opcao >= 1");
            tabela.HasCheckConstraint("ck_participacoes_na_classificacao_modalidades", "cardinality(modalidades) >= 1");
            tabela.HasCheckConstraint("ck_participacoes_na_classificacao_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDaParticipacao>()})");
            tabela.HasCheckConstraint("ck_participacoes_na_classificacao_notas", "nota_final >= 0 AND nota_sem_acrescimo >= 0");
            tabela.HasCheckConstraint("ck_participacoes_na_classificacao_classificavel",
                $"situacao <> {Classificavel} OR num_nulls(nota_final, nota_sem_acrescimo, acrescimo_aplicado, posicao) = 0");
            tabela.HasCheckConstraint("ck_participacoes_na_classificacao_eliminada",
                $"situacao <> {Eliminada} OR (num_nonnulls(nota_final, nota_sem_acrescimo, acrescimo_aplicado, posicao, empate_sem_criterio) = 0 "
                + "AND NOT em_disputa_pela_ultima_vaga)");
            ConfigurarRestricoesDaPosicao(tabela);
            ConfigurarRestricoesDoDesempate(tabela);
        });

    private static void ConfigurarRestricoesDaPosicao(TableBuilder<ParticipacaoNoCalculo> tabela)
    {
        tabela.HasCheckConstraint("ck_participacoes_na_classificacao_posicao", "posicao >= 1");
        tabela.HasCheckConstraint("ck_participacoes_na_classificacao_empate", "empate_sem_criterio >= 1");
        tabela.HasCheckConstraint("ck_participacoes_na_classificacao_disputa", "NOT em_disputa_pela_ultima_vaga OR empate_sem_criterio IS NOT NULL");
    }

    private static void ConfigurarRestricoesDoDesempate(TableBuilder<ParticipacaoNoCalculo> tabela)
    {
        tabela.HasCheckConstraint("ck_participacoes_na_classificacao_criterio_completo",
            "num_nulls(criterio_desempate_ordem, criterio_desempate_codigo, criterio_desempate_versao) IN (0, 3)");
        tabela.HasCheckConstraint("ck_participacoes_na_classificacao_criterio_area",
            $"(criterio_desempate_area IS NOT NULL) = (criterio_desempate_codigo IS NOT DISTINCT FROM {PorAreaDoEnem})");
        // Quem foi eliminado não tem posição, e a comparação com o valor vazio deixaria a linha passar.
        tabela.HasCheckConstraint("ck_participacoes_na_classificacao_criterio_posicao",
            "COALESCE(posicao, 1) > 1 OR num_nonnulls(criterio_desempate_ordem, criterio_desempate_codigo, criterio_desempate_versao, criterio_desempate_area) = 0");
    }

    private static void ConfigurarIdentificacao(EntityTypeBuilder<ParticipacaoNoCalculo> builder)
    {
        builder.HasKey(p => new { p.CalculoId, p.InscricaoId, p.OfertaCursoOrigemId }).HasName("pk_participacoes_na_classificacao");
        builder.Property(p => p.CalculoId).HasComment("Cálculo da classificação.");
        builder.Property(p => p.InscricaoId).HasComment("Inscrição que participa da classificação.");
        builder.Property(p => p.OfertaCursoOrigemId).HasComment("Oferta de curso que a pessoa escolheu.");
        builder.Property(p => p.NumeroDaOpcao).HasColumnType("smallint").HasComment("Ordem da opção de curso na inscrição: 1 para a primeira, 2 para a segunda.");
        builder.PrimitiveCollection(p => p.Modalidades).MapearModalidadesDaPessoa(
            "Códigos das modalidades em que a pessoa concorria na oferta quando o cálculo foi feito, em ordem alfabética.");
        builder.Property(p => p.Situacao).HasMaxLength(TamanhoDaSituacao).HasComment("Se a pessoa concorre na oferta ou foi eliminada nela.");
    }

    private static void ConfigurarNotaEPosicao(EntityTypeBuilder<ParticipacaoNoCalculo> builder)
    {
        builder.Property(p => p.NotaFinal).HasPrecision(NotaFinal.Precisao, NotaFinal.Escala)
            .HasComment("Nota final, já com o acréscimo e na precisão do edital; vazia para quem foi eliminado.");
        builder.Property(p => p.NotaSemAcrescimo).HasPrecision(NotaFinal.Precisao, NotaFinal.Escala)
            .HasComment("Nota final sem o acréscimo do Fator de Atenuação das Desigualdades de Acesso; vazia para quem foi eliminado.");
        builder.Property(p => p.AcrescimoAplicado)
            .HasComment("Se a nota final tem o acréscimo do Fator de Atenuação das Desigualdades de Acesso; vazio para quem foi eliminado.");
        builder.Property(p => p.Posicao)
            .HasComment("Posição na oferta, com a primeira e a segunda opção numeradas juntas. Não indica vaga. Vazia para quem foi eliminado.");
        builder.Property(p => p.EmpateSemCriterio)
            .HasComment("Número do empate que nenhum critério do edital resolve, igual para todas as pessoas empatadas; vazio sem empate.");
        builder.Property(p => p.EmDisputaPelaUltimaVaga).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Se a pessoa disputa a última vaga com quem empatou. Junto da modalidade em disputa, revela a cota da pessoa.");
    }

    // A chave da participação também é coluna deste tipo e continua pessoal: só as colunas do critério, que podem revelar a idade ou outra
    // condição da pessoa, são sensíveis.
    private static void ConfigurarDesempate(OwnedNavigationBuilder<ParticipacaoNoCalculo, CriterioQueDesempatou> desempate)
    {
        desempate.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        desempate.Property(d => d.Ordem).HasColumnName("criterio_desempate_ordem").ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Ordem, no edital, do critério de desempate que separou a pessoa da posição anterior; vazia quando nenhum critério as separou.");
        desempate.Property(d => d.Codigo).HasColumnName("criterio_desempate_codigo").ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasMaxLength(EliminacaoNaEdicaoComparadaConfiguration.TamanhoDoCodigoDaRegra).IsRequired()
            .HasComment("Código da regra do critério que desempatou. Pode revelar a idade ou outra condição da pessoa.");
        desempate.Property(d => d.Versao).HasColumnName("criterio_desempate_versao").ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasMaxLength(EliminacaoNaEdicaoComparadaConfiguration.TamanhoDaVersaoDaRegra).IsRequired()
            .HasComment("Versão da regra do critério que desempatou.");
        desempate.Property(d => d.AreaDoEnem).HasColumnName("criterio_desempate_area").ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasMaxLength(EdicaoComparadaNaNotaConfiguration.TamanhoDaArea)
            .HasComment("Área do ENEM que separou as duas pessoas; vazia quando a regra não compara as áreas.");
    }

    private static void ConfigurarPartes(EntityTypeBuilder<ParticipacaoNoCalculo> builder)
    {
        builder.HasOne<InscricaoRecord>().WithMany().HasForeignKey(p => p.InscricaoId)
            .HasConstraintName("fk_participacoes_na_classificacao_inscricao").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.Edicoes).WithOne().HasForeignKey(e => new { e.CalculoId, e.InscricaoId, e.OfertaCursoOrigemId })
            .HasConstraintName("fk_edicoes_comparadas_na_nota_participacao").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(p => p.Edicoes).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasOne(p => p.Vaga).WithOne().HasForeignKey<ClassificadoNaVaga>(v => new { v.CalculoId, v.InscricaoId, v.OfertaCursoOrigemId })
            .HasConstraintName("fk_classificados_nas_vagas_participacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.Colocacoes).WithOne().HasForeignKey(c => new { c.CalculoId, c.InscricaoId, c.OfertaCursoOrigemId })
            .HasConstraintName("fk_colocacoes_na_lista_de_espera_participacao").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(p => p.Colocacoes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<ParticipacaoNoCalculo> builder)
    {
        builder.HasIndex(p => new { p.CalculoId, p.InscricaoId, p.NumeroDaOpcao }).IsUnique()
            .HasDatabaseName("ux_participacoes_na_classificacao_opcao");
        builder.HasIndex(p => new { p.CalculoId, p.OfertaCursoOrigemId, p.Posicao }).IsUnique()
            .HasDatabaseName("ux_participacoes_na_classificacao_posicao");
        builder.HasIndex(p => new { p.CalculoId, p.OfertaCursoOrigemId, p.InscricaoId }).HasFilter($"situacao = {Eliminada}")
            .HasDatabaseName("ix_participacoes_na_classificacao_eliminadas");
        builder.HasIndex(p => p.InscricaoId).HasDatabaseName("ix_participacoes_na_classificacao_inscricao");
    }
}

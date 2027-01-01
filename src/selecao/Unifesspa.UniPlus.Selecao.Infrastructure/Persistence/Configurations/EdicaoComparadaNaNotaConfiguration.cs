namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Globalization;
using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Configuração EF Core das edições do ENEM comparadas em cada participação, num cálculo registrado.</summary>
public sealed class EdicaoComparadaNaNotaConfiguration : IEntityTypeConfiguration<EdicaoComparadaNaNota>
{
    internal const int TamanhoDaEdicao = 60;
    private const int TamanhoDaSituacao = 15;
    private const int TamanhoDoMotivo = 30;
    internal const int TamanhoDaArea = 30;
    private const int TamanhoDaPresenca = 8;
    private const int DigitosDaNota = 7;

    // O fim do nome das colunas de cada área; cada uma tem a da nota e a da presença.
    private static readonly string[] Areas = ["redacao", "ciencias_da_natureza", "ciencias_humanas", "linguagens", "matematica"];

    private static readonly string Valida = SqlDosCodigosDeContrato.Literal(SituacaoDaEdicaoComparada.Valida);
    private static readonly string SemResultado = SqlDosCodigosDeContrato.Literal(SituacaoDaEdicaoComparada.SemResultado);
    private static readonly string Ausente = SqlDosCodigosDeContrato.Literal(SituacaoDaProvaNoEnem.Ausente);
    private static readonly string DesempatePorArea = SqlDosCodigosDeContrato.Literal(MotivoDaEscolhaDaEdicao.DesempatePorArea);

    public void Configure(EntityTypeBuilder<EdicaoComparadaNaNota> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarIdentificacao(builder);
        ConfigurarComparacao(builder);
        builder.OwnsOne(e => e.NotasDasAreas, ConfigurarNotasDasAreas);
        builder.HasMany(e => e.Eliminacoes).WithOne()
            .HasForeignKey(e => new { e.CalculoId, e.InscricaoId, e.OfertaCursoOrigemId, e.EtapaId, e.EdicaoCodigo })
            .HasConstraintName("fk_eliminacoes_da_classificacao_edicao").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(e => e.Eliminacoes).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(e => new { e.CalculoId, e.InscricaoId, e.OfertaCursoOrigemId, e.EtapaId }).IsUnique().HasFilter("usada")
            .HasDatabaseName("ux_edicoes_comparadas_na_nota_usada");
    }

    private static void ConfigurarTabela(EntityTypeBuilder<EdicaoComparadaNaNota> builder) =>
        builder.ToTable("edicoes_comparadas_na_nota", tabela =>
        {
            tabela.HasComment("As edições do ENEM comparadas para dar a nota de cada participação, em um cálculo da classificação. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDaEdicaoComparada>()})");
            tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_motivo", $"motivo_da_escolha IN ({SqlDosCodigosDeContrato.Lista<MotivoDaEscolhaDaEdicao>()})");
            ConfigurarRestricoesDosValores(tabela);
            tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_redacao", $"faltou_a_redacao = (situacao_redacao IS NOT DISTINCT FROM {Ausente})");
            ConfigurarRestricoesDasNotasDasAreas(tabela);
            tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_usada", $"NOT usada OR situacao = {Valida}");
            tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_motivo_da_usada", "usada = (motivo_da_escolha IS NOT NULL)");
            tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_area",
                $"(area_do_desempate IS NOT NULL) = (motivo_da_escolha IS NOT DISTINCT FROM {DesempatePorArea})");
        });

    private static void ConfigurarRestricoesDosValores(TableBuilder<EdicaoComparadaNaNota> tabela)
    {
        tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_valor", "valor_comparado >= 0");
        tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_valor_ausente", $"(situacao = {SemResultado}) = (valor_comparado IS NULL)");
        tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_sem_acrescimo", "valor_sem_acrescimo >= 0");
        tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_sem_acrescimo_ausente", "(valor_sem_acrescimo IS NULL) = (valor_comparado IS NULL)");
    }

    private static void ConfigurarRestricoesDasNotasDasAreas(TableBuilder<EdicaoComparadaNaNota> tabela)
    {
        string colunas = string.Join(", ", Areas.SelectMany(static area => new[] { $"nota_{area}", $"situacao_{area}" }));
        tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_areas",
            $"num_nonnulls({colunas}) = CASE WHEN situacao = {SemResultado} THEN 0 ELSE {Areas.Length * 2} END");
        tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_notas_das_areas",
            string.Join(" AND ", Areas.Select(static area => $"nota_{area} BETWEEN 0 AND {EscalaDaNotaDoEnem.Maxima.ToString(CultureInfo.InvariantCulture)}")));
        tabela.HasCheckConstraint("ck_edicoes_comparadas_na_nota_situacoes_das_areas",
            string.Join(" AND ", Areas.Select(static area => $"situacao_{area} IN ({SqlDosCodigosDeContrato.Lista<SituacaoDaProvaNoEnem>()})")));
    }

    private static void ConfigurarIdentificacao(EntityTypeBuilder<EdicaoComparadaNaNota> builder)
    {
        builder.HasKey(e => new { e.CalculoId, e.InscricaoId, e.OfertaCursoOrigemId, e.EtapaId, e.EdicaoCodigo }).HasName("pk_edicoes_comparadas_na_nota");
        builder.Property(e => e.CalculoId).HasComment("Cálculo da classificação.");
        builder.Property(e => e.InscricaoId).HasComment("Inscrição que indicou a edição.");
        builder.Property(e => e.OfertaCursoOrigemId).HasComment("Oferta de curso cujos pesos deram a nota.");
        builder.Property(e => e.EtapaId).HasComment("Etapa do ENEM na versão publicada, guardada por valor.");
        builder.Property(e => e.EdicaoCodigo).HasMaxLength(TamanhoDaEdicao).IsRequired().HasComment("Código da edição do ENEM.");
    }

    private static void ConfigurarComparacao(EntityTypeBuilder<EdicaoComparadaNaNota> builder)
    {
        builder.Property(e => e.Situacao).HasMaxLength(TamanhoDaSituacao).HasComment("O que o cálculo apurou da edição.");
        builder.Property(e => e.ValorComparado).HasPrecision(NotaFinal.Precisao, NotaFinal.Escala)
            .HasComment("Valor usado para comparar as edições entre si; vazio só na edição sem resultado.");
        builder.Property(e => e.ValorSemAcrescimo).HasPrecision(NotaFinal.Precisao, NotaFinal.Escala)
            .HasComment("Valor da edição sem o acréscimo do Fator de Atenuação das Desigualdades de Acesso; vazio só na edição sem resultado.");
        builder.Property(e => e.FaltouARedacao).HasComment("Se o zero da Redação vem da ausência nessa prova, e não de uma nota obtida.");
        builder.Property(e => e.Usada).HasComment("Se a nota da participação é a desta edição.");
        builder.Property(e => e.MotivoDaEscolha).HasMaxLength(TamanhoDoMotivo).HasComment("Por que a edição foi a usada; vazio nas demais.");
        builder.Property(e => e.AreaDoDesempate).HasMaxLength(TamanhoDaArea)
            .HasComment("Área do ENEM que decidiu a escolha; vazia quando o motivo não é o desempate por área.");
    }

    private static void ConfigurarNotasDasAreas(OwnedNavigationBuilder<EdicaoComparadaNaNota, NotasDasAreasDoEnem> notas)
    {
        notas.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarArea(notas, n => n.Redacao, n => n.SituacaoDaRedacao, "redacao", "Redação");
        ConfigurarArea(notas, n => n.CienciasDaNatureza, n => n.SituacaoDeCienciasDaNatureza, "ciencias_da_natureza", "Ciências da Natureza");
        ConfigurarArea(notas, n => n.CienciasHumanas, n => n.SituacaoDeCienciasHumanas, "ciencias_humanas", "Ciências Humanas");
        ConfigurarArea(notas, n => n.Linguagens, n => n.SituacaoDeLinguagens, "linguagens", "Linguagens");
        ConfigurarArea(notas, n => n.Matematica, n => n.SituacaoDeMatematica, "matematica", "Matemática");
    }

    private static void ConfigurarArea(
        OwnedNavigationBuilder<EdicaoComparadaNaNota, NotasDasAreasDoEnem> notas, Expression<Func<NotasDasAreasDoEnem, decimal>> nota,
        Expression<Func<NotasDasAreasDoEnem, SituacaoDaProvaNoEnem>> situacao, string coluna, string area)
    {
        notas.Property(nota).HasColumnName($"nota_{coluna}").HasPrecision(DigitosDaNota, NotasDasAreasDoEnem.Casas).IsRequired()
            .HasComment($"Nota de {area} usada no cálculo; vazia só na edição sem resultado.");
        notas.Property(situacao).HasColumnName($"situacao_{coluna}").HasMaxLength(TamanhoDaPresenca).IsRequired()
            .HasComment($"Se a pessoa fez a prova de {area}; vazia só na edição sem resultado.");
    }
}

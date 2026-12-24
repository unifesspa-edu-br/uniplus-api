namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>O eixo de pontuação do processo: as etapas, os critérios de desempate e a classificação.</summary>
public sealed class AvaliacaoDeclarada
{
    public AvaliacaoDeclarada(IReadOnlyList<EtapaProcesso> etapas, IReadOnlyList<CriterioDesempate> criteriosDesempate, ConfiguracaoClassificacao? classificacao,
        ConferenciasDasBancasPorChave? conferenciasDasBancas = null)
    {
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(criteriosDesempate);
        Etapas = [.. etapas];
        CriteriosDesempate = [.. criteriosDesempate];
        Classificacao = classificacao;
        ConferenciasDasBancas = conferenciasDasBancas ?? new([]);
    }

    internal static AvaliacaoDeclarada DasIdentidades(
        IReadOnlyList<EtapaProcesso> etapas, IReadOnlyList<CriterioDesempate> criterios, ConfiguracaoClassificacao? classificacao,
        IEnumerable<IdentidadeDaBanca> identidades) => new(etapas, criterios, classificacao)
        {
            ConferenciasDasBancas = ConferenciasDasBancasPorChave.DasIdentidades(identidades, LugarDaBanca.Etapa),
            ChavesDasBancasRetiradas = IdentidadeDaBanca.ChavesRetiradas(identidades, LugarDaBanca.Etapa),
        };

    public IReadOnlyList<EtapaProcesso> Etapas { get; }

    public IReadOnlyList<ChaveLocal> ChavesDasBancasRetiradas { get; internal init; } = [];

    public ConferenciasDasBancasPorChave ConferenciasDasBancas { get; internal init; } = new([]);

    public IReadOnlyList<CriterioDesempate> CriteriosDesempate { get; }

    public ConfiguracaoClassificacao? Classificacao { get; }

    /// <summary>
    /// Divisor da média da nota final: soma dos pesos das etapas que compõem
    /// a nota (caráter classificatória ou ambas, com peso declarado). Fórmula:
    /// <c>NOTA FINAL = Soma(Etapa × peso) / fator_de_divisão</c>, antes do FADA.
    /// </summary>
    public decimal CalcularDivisorMedia() =>
        Etapas.Where(e => e.ComponeNota).Sum(e => e.Peso!.Value);

    /// <summary>O nome que o quadro de pesos por área do edital dá à área do ENEM.</summary>
    /// <param name="codigo">O código da área, como <c>REDACAO</c>.</param>
    /// <exception cref="ArgumentException">A avaliação não tem a área no quadro.</exception>
    public string NomeDaAreaDoEnem(string codigo) =>
        Classificacao?.QuadroPesoAreaEnem.SelectMany(static grupo => grupo.Areas)
            .FirstOrDefault(area => string.Equals(area.Codigo, codigo, StringComparison.Ordinal))?.Rotulo
        ?? throw new ArgumentException($"A área {codigo} não está no quadro de pesos por área da avaliação informada.", nameof(codigo));
}

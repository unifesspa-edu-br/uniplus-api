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
            ChavesDasBancasRetiradas = [.. identidades.Where(banca => banca.Lugar == LugarDaBanca.Etapa && banca.RetiradaNaVersao is not null).Select(static banca => banca.Chave)],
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
}

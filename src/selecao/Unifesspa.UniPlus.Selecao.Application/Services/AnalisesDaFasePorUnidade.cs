namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma análise e a unidade que cuida das bancas dela.</summary>
internal sealed record AnaliseNaUnidade(AnaliseComBancas Analise, UnidadeDaFase Unidade);

/// <summary>As análises de uma fase em que a unidade define o modo de distribuição, com a unidade de cada uma.</summary>
/// <param name="FaseChave">A chave da fase, pela qual as chamadas dela se reconhecem.</param>
/// <param name="DaFase">A unidade da fase; nula quando a fase não tem unidade.</param>
/// <param name="Analises">As análises da fase e, em seguida, as de cada etapa dela; fica de fora a que nenhuma unidade cuida.</param>
internal sealed record AnalisesDaFasePorUnidade(string FaseChave, UnidadeDaFase? DaFase, IReadOnlyList<AnaliseNaUnidade> Analises)
{
    /// <summary>As unidades em que se decide o acesso, sem repetição: as das análises ou, sem análise alguma, a da fase.</summary>
    internal IReadOnlyList<UnidadeDaFase> Unidades => Analises.Count > 0
        ? [.. Analises.Select(static analise => analise.Unidade).Distinct()]
        : DaFase is null ? [] : [DaFase];

    internal static AnalisesDaFasePorUnidade Da(FaseCronograma fase, ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(fase);
        ArgumentNullException.ThrowIfNull(configuracao);
        Guid? daFase = fase.UnidadeResponsavel?.OrigemId;

        return new(
            fase.Chave.Valor,
            UnidadeQueCuidaDasBancas.Da(fase.Id, daFase, declaradaNaEtapa: null),
            [.. AnaliseComBancas.Da(fase, configuracao)
                .Where(static analise => analise.AceitaFormaDeEncaminhamento)
                .Select(analise => (Analise: analise, Unidade: UnidadeQueCuidaDasBancas.Da(fase.Id, daFase, Declarada(configuracao, analise.EtapaId))))
                .Where(static item => item.Unidade is not null)
                .Select(static item => new AnaliseNaUnidade(item.Analise, item.Unidade!))]);
    }

    private static Guid? Declarada(ConfiguracaoPublicada configuracao, Guid? etapaId) =>
        configuracao.Avaliacao.Etapas.FirstOrDefault(etapa => etapa.Id == etapaId)?.UnidadeDasBancas?.OrigemId;
}

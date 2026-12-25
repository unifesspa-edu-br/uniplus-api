namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma análise e a unidade que cuida das bancas dela.</summary>
/// <param name="Analise">A análise que a versão vigente do edital declara.</param>
/// <param name="Unidade">A fase e a unidade em que se decide o acesso à análise.</param>
/// <param name="DadosDaUnidade">A sigla e o nome dessa unidade, como o edital os publicou.</param>
internal sealed record AnaliseNaUnidade(AnaliseComBancas Analise, UnidadeDaFase Unidade, UnidadeResponsavelSnapshot DadosDaUnidade);

/// <summary>As análises com bancas de uma fase, com a unidade que cuida de cada uma.</summary>
/// <param name="FaseChave">A chave da fase, pela qual as chamadas dela se reconhecem.</param>
/// <param name="DaFase">A unidade da fase; nula quando a fase não tem unidade.</param>
/// <param name="Analises">As análises da fase e, em seguida, as de cada etapa dela; fica de fora a que nenhuma unidade cuida.</param>
internal sealed record AnalisesDaFasePorUnidade(string FaseChave, UnidadeDaFase? DaFase, IReadOnlyList<AnaliseNaUnidade> Analises)
{
    /// <summary>As unidades em que se decide o acesso, sem repetição: as das análises ou, sem análise alguma, a da fase.</summary>
    internal IReadOnlyList<UnidadeDaFase> Unidades => Analises.Count > 0
        ? [.. Analises.Select(static analise => analise.Unidade).Distinct()]
        : DaFase is null ? [] : [DaFase];

    /// <summary>Só as análises que contam para o acesso pedido; as unidades passam a ser as delas.</summary>
    internal AnalisesDaFasePorUnidade SoAsQue(Func<AnaliseComBancas, bool> contam) =>
        this with { Analises = [.. Analises.Where(item => contam(item.Analise))] };

    internal static AnalisesDaFasePorUnidade Da(FaseCronograma fase, ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(fase);
        ArgumentNullException.ThrowIfNull(configuracao);

        return new(
            fase.Chave.Valor,
            UnidadeQueCuidaDasBancas.Da(fase.Id, fase.UnidadeResponsavel?.OrigemId, declaradaNaEtapa: null),
            [.. AnaliseComBancas.Da(fase, configuracao)
                .Select(analise => (Analise: analise, Dados: UnidadeQueCuidaDasBancas.Da(fase.UnidadeResponsavel, Declarada(configuracao, analise.EtapaId))))
                .Where(static item => item.Dados is not null)
                .Select(item => new AnaliseNaUnidade(item.Analise, new(fase.Id, item.Dados!.OrigemId), item.Dados!))]);
    }

    private static UnidadeResponsavelSnapshot? Declarada(ConfiguracaoPublicada configuracao, Guid? etapaId) =>
        configuracao.Avaliacao.Etapas.FirstOrDefault(etapa => etapa.Id == etapaId)?.UnidadeDasBancas;
}

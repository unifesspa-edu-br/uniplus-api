namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma análise e a unidade que cuida das bancas dela.</summary>
/// <param name="Analise">A análise que a versão vigente do edital declara.</param>
/// <param name="Unidade">A fase e a unidade em que se decide o acesso à análise.</param>
/// <param name="DadosDaUnidade">A sigla e o nome dessa unidade, como o edital os publicou.</param>
internal sealed record AnaliseNaUnidade(AnaliseComBancas Analise, UnidadeDaFase Unidade, UnidadeResponsavelSnapshot DadosDaUnidade)
{
    /// <summary>A regra de recurso da fase; nula quando a fase não admite recurso ou a análise é cuidada por outra unidade que não a da fase.</summary>
    internal RegraRecursoFase? RegraDeRecursoDaFase { get; init; }

    /// <summary>A etapa em que a análise acontece; nula quando ela acontece na própria fase.</summary>
    internal EtapaProcesso? Etapa { get; init; }

    /// <summary>As modalidades que as bancas atendem, com o nome que o edital lhes dá.</summary>
    internal required IReadOnlyList<ModalidadeNaAnaliseDto> Modalidades { get; init; }

    /// <summary>Se as modalidades que as bancas declaram cobrem todas as que o processo oferta.</summary>
    internal required bool AtendeTodasAsModalidades { get; init; }
}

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
                .Select(analise => NaUnidade(analise, fase, configuracao))
                .OfType<AnaliseNaUnidade>()]);
    }

    /// <summary>Junta à análise a unidade que cuida das bancas dela e o que o edital declara para ela; nula quando nenhuma unidade cuida.</summary>
    private static AnaliseNaUnidade? NaUnidade(AnaliseComBancas analise, FaseCronograma fase, ConfiguracaoPublicada configuracao)
    {
        EtapaProcesso? etapa = configuracao.Avaliacao.Etapas.FirstOrDefault(declarada => declarada.Id == analise.EtapaId);
        return UnidadeQueCuidaDasBancas.Da(fase.UnidadeResponsavel, etapa?.UnidadeDasBancas) is { } dados
            ? new(analise, new(fase.Id, dados.OrigemId), dados)
            {
                Etapa = etapa,
                RegraDeRecursoDaFase = dados.OrigemId == fase.UnidadeResponsavel?.OrigemId ? fase.RegraRecurso : null,
                Modalidades = [.. analise.Modalidades.Select(codigo => new ModalidadeNaAnaliseDto(codigo, configuracao.Vagas.NomeDaModalidade(codigo)))],
                AtendeTodasAsModalidades = analise.AtendeTodas(configuracao.Vagas.ModalidadesOferecidas),
            }
            : null;
    }
}

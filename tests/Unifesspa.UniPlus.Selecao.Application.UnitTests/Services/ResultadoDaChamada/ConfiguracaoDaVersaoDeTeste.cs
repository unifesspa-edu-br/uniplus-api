namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que uma versão do edital declara: as fases, as etapas, os formulários e o nome do ato do resultado.</summary>
internal sealed record ConfiguracaoDaVersaoDeTeste(params FaseCronograma[] Fases)
{
    internal IReadOnlyList<EtapaProcesso> Etapas { get; init; } = [];

    internal IReadOnlyList<FormularioProcesso> Formularios { get; init; } = [];

    internal string NomeDoAto { get; init; } = CenarioDoResultadoDaChamada.NomeDoAto;

    internal ConfiguracaoDivulgacao? Divulgacao { get; init; }

    /// <summary>O último dia que o calendário de dias úteis da versão cobre.</summary>
    internal DateOnly FimDoCalendario { get; init; } = new(2026, 12, 31);

    /// <summary>Quando a versão passou a valer; sem ele, antes de todas as chamadas.</summary>
    internal DateTimeOffset? VigenteAPartirDe { get; init; }

    internal EnvelopeReidratado ConfiguracaoReidratada() => new(
        new ConfiguracaoPublicada(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, RegrasDoCatalogoDeTeste.AvancaDataUtil.Referencia(), Fases),
            new AvaliacaoDeclarada([.. Etapas], [], null),
            new VagasDeclaradas([], new(1, false), false, null, null, null, null),
            new ExigenciasDeclaradas([], []),
            new ColetaDeclarada([], [], [.. Formularios], [], [], [], null),
            new DivulgacaoETaxaDeclaradas(Divulgacao, null), null),
        DadosEdital.Criar("001/2026", CenarioDoResultadoDaChamada.Publicacao, CenarioDoResultadoDaChamada.FimDoEnvio, Guid.CreateVersion7()).Value!,
        new string('a', 64), "America/Belem", retificacao: null, conformidade: null,
        dadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado>(StringComparer.Ordinal)
        {
            [CenarioDoResultadoDaChamada.Ato] = new(CenarioDoResultadoDaChamada.Ato, NomeDoAto, false, true, false),
        }, CalendarioDiasUteis: Calendario()));

    private CalendarioDiasUteisCongelado Calendario() => CalendarioDiasUteisCongelado.Criar(
        Guid.CreateVersion7(), "2026", CoberturaDoCalendarioCongelada.Criar(new DateOnly(2026, 1, 1), FimDoCalendario).Value!,
        [DiaNaoUtilCongelado.Criar(new DateOnly(2026, 1, 1), "NACIONAL", null, null, null).Value!]).Value!;
}

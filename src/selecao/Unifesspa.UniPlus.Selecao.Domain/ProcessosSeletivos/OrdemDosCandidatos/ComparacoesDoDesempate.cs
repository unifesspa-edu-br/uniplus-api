namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

using System.Collections.Frozen;
using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As comparações de cada critério de desempate do catálogo, pelo código e pela versão da regra.</summary>
public static class ComparacoesDoDesempate
{
    private const string FaixaEtaria = "FAIXA_ETARIA";

    private static readonly FrozenDictionary<(string Codigo, string Versao), Func<CriterioDesempate, IEnumerable<ComparacaoDoDesempate>>> Funcoes =
        new Dictionary<(string, string), Func<CriterioDesempate, IEnumerable<ComparacaoDoDesempate>>>
        {
            { Chave(RegraDeDesempate.MaiorNotaPorAreaDoEnem), Registrar<ParametrosDesempateMaiorNotaAreaEnem>(PorAreaDoEnem) },
            { Chave(RegraDeDesempate.MaiorNotaNaEtapa), Registrar<ParametrosDesempateMaiorNotaEtapa>(PorEtapa) },
            { Chave(RegraDeDesempate.MaiorIdade), Registrar<ParametrosDesempateMaiorIdade>(PorDataDeNascimento) },
            { Chave(RegraDeDesempate.Idoso), Registrar<ParametrosDesempateIdoso>(PorIdadeMinima) },
            { Chave(RegraDeDesempate.CondicaoSobreDado), Registrar<ParametrosDesempatePredicadoDado>(PorCondicaoDeclarada) },
        }.ToFrozenDictionary();

    /// <summary>Se há comparação para a regra de desempate naquela versão.</summary>
    public static bool Possui(string codigo, string versao) => Funcoes.ContainsKey((codigo, versao));

    /// <summary>As comparações dos critérios, na ordem do desempate.</summary>
    /// <exception cref="InvalidOperationException">A versão publicada cita uma regra de desempate sem comparação.</exception>
    internal static IReadOnlyList<ComparacaoDoDesempate> De(IReadOnlyList<CriterioDesempate> criterios) =>
        [.. criterios.OrderBy(static criterio => criterio.Ordem).SelectMany(static criterio => FuncaoDe(criterio.Regra)(criterio))];

    private static (string, string) Chave(RegraDeDesempate regra) => (regra.Codigo(), VersoesDasRegrasDoCatalogo.Primeira);

    private static Func<CriterioDesempate, IEnumerable<ComparacaoDoDesempate>> Registrar<TParametros>(
        Func<CriterioDesempate, TParametros, IEnumerable<ComparacaoDoDesempate>> funcao)
        where TParametros : ParametrosCriterioDesempate =>
        criterio => criterio.Parametros is TParametros parametros
            ? funcao(criterio, parametros)
            : throw new InvalidOperationException("Os parâmetros não correspondem à regra de desempate.");

    private static Func<CriterioDesempate, IEnumerable<ComparacaoDoDesempate>> FuncaoDe(ReferenciaRegra regra) =>
        Funcoes.TryGetValue((regra.Codigo, regra.Versao), out Func<CriterioDesempate, IEnumerable<ComparacaoDoDesempate>>? funcao)
            ? funcao
            : throw new InvalidOperationException($"Não há comparação para a regra de desempate {regra.Codigo}, versão {regra.Versao}.");

    private static IEnumerable<ComparacaoDoDesempate> PorAreaDoEnem(CriterioDesempate criterio, ParametrosDesempateMaiorNotaAreaEnem parametros) =>
        parametros.Areas.Select(area => new ComparacaoDoDesempate(criterio, area,
            candidato => candidato.NotaPorArea.TryGetValue(area, out decimal nota) ? nota : null));

    private static IEnumerable<ComparacaoDoDesempate> PorEtapa(CriterioDesempate criterio, ParametrosDesempateMaiorNotaEtapa parametros) =>
        [new(criterio, null, candidato => candidato.NotaPorEtapa.TryGetValue(parametros.EtapaId, out decimal nota) ? nota : null)];

    // Quem nasceu antes vem primeiro, e a comparação põe o maior valor na frente: por isso o sinal trocado.
    private static IEnumerable<ComparacaoDoDesempate> PorDataDeNascimento(CriterioDesempate criterio, ParametrosDesempateMaiorIdade parametros) =>
        [new(criterio, null, static candidato => -candidato.DataDeNascimento?.DayNumber)];

    // A idade é o dado calculado na data de referência congelada (ADR-0181): aqui ela só é comparada, nunca calculada.
    private static IEnumerable<ComparacaoDoDesempate> PorIdadeMinima(CriterioDesempate criterio, ParametrosDesempateIdoso parametros) =>
        [PorCondicao(criterio, CondicaoDnf.Criar(FaixaEtaria, Operador.MaiorIgual, JsonSerializer.SerializeToElement(parametros.IdadeMinima)).Value!)];

    private static IEnumerable<ComparacaoDoDesempate> PorCondicaoDeclarada(CriterioDesempate criterio, ParametrosDesempatePredicadoDado parametros) =>
        [PorCondicao(criterio, parametros.Condicao)];

    private static ComparacaoDoDesempate PorCondicao(CriterioDesempate criterio, CondicaoDnf condicao)
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        return new(criterio, null, candidato => predicado.Avaliar(candidato.Dados) switch
        {
            Ternario.Verdadeiro => 1m,
            Ternario.Falso => 0m,
            _ => null,
        });
    }
}

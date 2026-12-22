namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Pessoas candidatas, identificadas só pelo número, e os critérios de desempate que as comparam.</summary>
internal static class CandidatosDeTeste
{
    internal static readonly IReadOnlyList<string> AreasDoEdital =
        [AreaDoEnem.Redacao, AreaDoEnem.Linguagens, AreaDoEnem.Matematica, AreaDoEnem.CienciasDaNatureza, AreaDoEnem.CienciasHumanas];

    internal static CandidatoNaOferta Pessoa(int numero, decimal notaFinal = 650.12m) => new(
        Identidade(numero), $"{numero:D8}", notaFinal, new Dictionary<string, decimal>(), new Dictionary<Guid, decimal>(), null,
        new Dictionary<string, DadoResolvido>());

    internal static Guid Identidade(int numero) => new(numero, 0, 0, new byte[8]);

    internal static CandidatoNaOferta ComAreas(this CandidatoNaOferta pessoa, params decimal[] notas) =>
        pessoa with { NotaPorArea = AreasDoEdital.Zip(notas).ToDictionary(static par => par.First, static par => par.Second) };

    internal static CandidatoNaOferta NascidaEm(this CandidatoNaOferta pessoa, int ano, int mes, int dia) =>
        pessoa with { DataDeNascimento = new DateOnly(ano, mes, dia) };

    internal static CandidatoNaOferta ComDado(this CandidatoNaOferta pessoa, string codigo, DadoResolvido dado) =>
        pessoa with { Dados = new Dictionary<string, DadoResolvido> { [codigo] = dado } };

    internal static DadoResolvido Valor<T>(T valor) => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(valor));

    internal static CriterioDesempate PorAreas(int ordem = 1) => Criterio(ordem, new ParametrosDesempateMaiorNotaAreaEnem(AreasDoEdital));

    internal static CriterioDesempate PorIdade(int ordem = 2) => Criterio(ordem, new ParametrosDesempateMaiorIdade());

    internal static CriterioDesempate PorCondicao(string dado, Operador operador, object valor) => Criterio(1,
        new ParametrosDesempatePredicadoDado(CondicaoDnf.Criar(dado, operador, JsonSerializer.SerializeToElement(valor)).Value!));

    internal static CriterioDesempate Criterio(int ordem, ParametrosCriterioDesempate parametros, string versao = "v1") => CriterioDesempate.Criar(
        ordem, ReferenciaRegra.De(parametros.RegraCorrespondente().Codigo(), versao, new string('a', 64)), parametros).Value!;

    internal static IReadOnlyList<int> Numeros(OrdemDaOferta ordem) =>
        [.. ((OrdemCalculada)ordem).Posicoes.Select(static posicao => Numero(posicao.InscricaoId))];

    internal static int Numero(Guid inscricao) => BitConverter.ToInt32(inscricao.ToByteArray());
}

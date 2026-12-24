namespace Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As edições do ENEM que o cálculo comparou para dar a nota de uma pessoa num curso.</summary>
internal static class EdicoesDaPessoaNoCalculo
{
    /// <param name="participacao">A da pessoa no curso, com as edições carregadas.</param>
    /// <param name="avaliacao">A da versão publicada que o cálculo leu.</param>
    internal static IReadOnlyList<EdicaoDaPessoaNoCalculoDto> De(ParticipacaoNoCalculo participacao, AvaliacaoDeclarada avaliacao) =>
        [.. participacao.Edicoes.OrderBy(static edicao => edicao.EdicaoCodigo, StringComparer.Ordinal).Select(edicao => Edicao(edicao, avaliacao))];

    private static EdicaoDaPessoaNoCalculoDto Edicao(EdicaoComparadaNaNota edicao, AvaliacaoDeclarada avaliacao) => new()
    {
        Edicao = edicao.EdicaoCodigo,
        Situacao = CodigoComRotulo<SituacaoDaEdicaoComparada>.De(edicao.Situacao),
        Valor = edicao.ValorComparado,
        ValorSemAcrescimo = edicao.ValorSemAcrescimo,
        NotasDasAreas = [.. (edicao.NotasDasAreas?.PorArea() ?? []).Select(area => new NotaDaAreaNoCalculoDto(
            AreasDoEnemNoCalculo.Da(area.AreaCodigo, avaliacao), area.Nota, area.Situacao == SituacaoDaProvaNoEnem.Presente))],
        Usada = edicao.Usada,
        MotivoDaEscolha = edicao.MotivoDaEscolha is { } motivo ? CodigoComRotulo<MotivoDaEscolhaDaEdicao>.De(motivo) : null,
        AreaDoDesempate = edicao.AreaDoDesempate is { } area ? AreasDoEnemNoCalculo.Da(area, avaliacao) : null,
        ZeroPorAusencia = edicao.FaltouARedacao,
        Causas = CausasDaEliminacaoNoCalculo.Da(edicao, avaliacao),
    };
}

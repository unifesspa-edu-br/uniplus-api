namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;

/// <summary>Os filtros das pessoas de uma análise. Só a análise é obrigatória; o que não vier não filtra.</summary>
public sealed record ConsultarConvocacoesDaAnaliseRequest
{
    /// <summary>A análise.</summary>
    [ObrigatorioNoContrato]
    public Guid? AnaliseId { get; init; }

    /// <summary>A chamada.</summary>
    public Guid? ChamadaId { get; init; }

    /// <summary>A situação na análise.</summary>
    [AceitaCodigosDe<SituacaoNaAnalise>]
    public string? Situacao { get; init; }

    /// <summary>A banca; só aparece quem já está nela.</summary>
    public Guid? BancaId { get; init; }

    /// <summary>O código da modalidade.</summary>
    public string? Modalidade { get; init; }

    /// <summary>O nome do curso, como a lista o mostra.</summary>
    public string? Curso { get; init; }

    /// <summary>A cidade do local de oferta, como a lista a mostra.</summary>
    public string? CidadeDoLocalDeOferta { get; init; }

    internal FiltrosPedidosDasConvocacoes ComoFiltros() => new()
    {
        AnaliseId = AnaliseId,
        ChamadaId = ChamadaId,
        Situacao = Situacao,
        BancaId = BancaId,
        Modalidade = Modalidade,
        Curso = Curso,
        CidadeDoLocalDeOferta = CidadeDoLocalDeOferta,
    };

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(ConsultarConvocacoesDaAnaliseRequest);
}

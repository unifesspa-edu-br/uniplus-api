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

    /// <summary>O código do tipo de deficiência; só na avaliação biopsicossocial.</summary>
    public string? TipoDeDeficiencia { get; init; }

    /// <summary>
    /// De 3 a 100 caracteres. Com algarismo, procura um trecho do número da inscrição; sem algarismo, cada palavra no nome, em
    /// qualquer ordem, sem distinguir acento nem maiúscula.
    /// </summary>
    public string? Busca { get; init; }

    internal FiltrosPedidosDasConvocacoes ComoFiltros() => new()
    {
        AnaliseId = AnaliseId,
        ChamadaId = ChamadaId,
        Situacao = Situacao,
        BancaId = BancaId,
        Modalidade = Modalidade,
        Curso = Curso,
        CidadeDoLocalDeOferta = CidadeDoLocalDeOferta,
        TipoDeDeficiencia = TipoDeDeficiencia,
        Busca = Busca,
    };

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(ConsultarConvocacoesDaAnaliseRequest);
}

namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;

/// <summary>Os filtros dos convocados para a avaliação biopsicossocial, que valem juntos; o que não vier não filtra.</summary>
public sealed record ConsultarConvocadosDaBiopsicossocialRequest
{
    /// <summary>
    /// De 3 a 100 caracteres. Com algarismo, procura um trecho do número da inscrição; sem algarismo, cada palavra no nome, em
    /// qualquer ordem, sem distinguir acento nem maiúscula.
    /// </summary>
    public string? Busca { get; init; }

    /// <summary>O código do tipo de deficiência; o que o edital não tem traz a relação vazia.</summary>
    public string? TipoDeDeficiencia { get; init; }

    /// <summary>O código da modalidade; o que o edital não tem traz a relação vazia.</summary>
    public string? Modalidade { get; init; }

    internal FiltrosDosConvocadosDaBiopsicossocial ComoFiltros() => new(Busca, TipoDeDeficiencia, Modalidade);

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(ConsultarConvocadosDaBiopsicossocialRequest);
}

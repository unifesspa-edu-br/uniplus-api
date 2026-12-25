namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;

/// <summary>Filtros do resumo das pessoas de uma análise. Só a análise é obrigatória.</summary>
public sealed class PedidoDoResumoDasConvocacoes
{
    [FromQuery(Name = "analiseId")]
    public Guid? AnaliseId { get; set; }

    [FromQuery(Name = "chamadaId")]
    public Guid? ChamadaId { get; set; }

    [FromQuery(Name = "bancaId")]
    public Guid? BancaId { get; set; }

    [FromQuery(Name = "modalidade")]
    public string? Modalidade { get; set; }

    [FromQuery(Name = "curso")]
    public string? Curso { get; set; }

    [FromQuery(Name = "cidadeDoLocalDeOferta")]
    public string? CidadeDoLocalDeOferta { get; set; }

    internal FiltrosPedidosDasConvocacoes ComoFiltros() => new()
    {
        AnaliseId = AnaliseId,
        ChamadaId = ChamadaId,
        BancaId = BancaId,
        Modalidade = Modalidade,
        Curso = Curso,
        CidadeDoLocalDeOferta = CidadeDoLocalDeOferta,
    };
}

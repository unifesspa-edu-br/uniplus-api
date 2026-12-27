namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A decisão do recurso divulgada à pessoa que recorreu.</summary>
public sealed record DecisaoPublicadaDto(
    DecisaoContestadaDto Decisao,
    CodigoComRotulo<ResultadoDoRecurso> Resultado,
    MotivoDaDecisaoPublicadaDto? Motivo,
    string Justificativa,
    BancaResponsavelPeloResultadoDto Banca,
    string UnidadeResponsavel,
    DateTimeOffset PublicadaEm)
{
    public override string ToString() => nameof(DecisaoPublicadaDto);
}

/// <summary>O motivo da decisão, conforme o edital.</summary>
public sealed record MotivoDaDecisaoPublicadaDto(string Codigo, string Descricao, IReadOnlyList<string> ItensDoEdital);

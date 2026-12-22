namespace Unifesspa.UniPlus.Ingresso.Application.DTOs;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;

/// <summary>O que o adiamento devolve: o fim que valia e o que passou a valer.</summary>
public sealed record ChamadaProrrogadaDto(
    Guid ChamadaId,
    int Numero,
    DateTimeOffset FimAnterior,
    DateTimeOffset FimDoEnvio,
    DateTimeOffset ProrrogadaEm)
{
    internal static ChamadaProrrogadaDto De(Chamada chamada, ProrrogacaoDaChamada prorrogacao) => new(
        chamada.Id, chamada.Numero, prorrogacao.FimAnterior, prorrogacao.FimNovo, prorrogacao.ProrrogadoEm);
}

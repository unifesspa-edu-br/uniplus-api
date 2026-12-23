namespace Unifesspa.UniPlus.Ingresso.Application.DTOs;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;

/// <summary>Uma chamada publicada com os adiamentos do fim do envio.</summary>
public sealed record ChamadaDetalhadaDto(
    Guid Id,
    int Numero,
    DateTimeOffset DataPublicacao,
    DateTimeOffset InicioDoEnvio,
    DateTimeOffset FimDoEnvio,
    int TotalDeConvocados,
    IReadOnlyList<AdiamentoDaChamadaDto> Adiamentos)
{
    internal static ChamadaDetalhadaDto De(ResumoDaChamada chamada, IReadOnlyList<ProrrogacaoDaChamada> prorrogacoes) => new(
        chamada.Id,
        chamada.Numero,
        chamada.DataPublicacao,
        chamada.InicioDoEnvio,
        chamada.FimDoEnvio,
        chamada.TotalDeConvocados,
        [.. prorrogacoes.Select(AdiamentoDaChamadaDto.De)]);
}

/// <summary>Um adiamento do fim do envio. Não diz quem adiou.</summary>
public sealed record AdiamentoDaChamadaDto(
    DateTimeOffset FimAnterior,
    DateTimeOffset FimNovo,
    string Motivo,
    DateTimeOffset AdiadoEm)
{
    internal static AdiamentoDaChamadaDto De(ProrrogacaoDaChamada prorrogacao) => new(
        prorrogacao.FimAnterior, prorrogacao.FimNovo, prorrogacao.Motivo, prorrogacao.ProrrogadoEm);
}

namespace Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O curso da lista de espera de uma inscrição, com o nome que a versão dela dá à oferta.</summary>
internal static class CursoDaManifestacao
{
    /// <returns>O curso, ou nulo quando a inscrição tem duas opções e não indica a da lista de espera.</returns>
    internal static CursoDaManifestacaoDto? De(OpcoesDeCursoDaInscricao opcoes, IReadOnlyList<OfertaDeCursoCertameDto> ofertasDaVersao) =>
        CursoDaListaDeEspera.De(opcoes) is { } ofertaId
            ? new(ofertaId, ofertasDaVersao.FirstOrDefault(oferta => oferta.OfertaCursoOrigemId == ofertaId)?.Nome)
            : null;
}

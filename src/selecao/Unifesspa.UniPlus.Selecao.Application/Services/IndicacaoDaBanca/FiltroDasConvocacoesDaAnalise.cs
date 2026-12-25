namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;

/// <summary>O que restringe as pessoas convocadas de uma análise; o que não foi informado não restringe.</summary>
internal sealed record FiltroDasConvocacoesDaAnalise
{
    internal Guid? ChamadaId { get; init; }

    internal SituacaoNaAnalise? Situacao { get; init; }

    internal Guid? BancaId { get; init; }

    internal string? Modalidade { get; init; }

    internal string? Curso { get; init; }

    internal string? CidadeDoLocalDeOferta { get; init; }

    internal bool Aceita(ChamadaPublicadaView chamada) => ChamadaId is null || chamada.ChamadaId == ChamadaId;

    /// <summary>Pelo que a convocação e a versão do edital já dizem, sem ler envio nem banca.</summary>
    internal bool Aceita(ConvocadoDaChamada convocado) =>
        Coincide(Modalidade, convocado.Modalidade)
        && Coincide(Curso, convocado.Oferta.CursoNome)
        && Coincide(CidadeDoLocalDeOferta, convocado.Oferta.CidadeDoLocalDeOferta);

    /// <summary>Pelo que se apurou de cada pessoa.</summary>
    internal bool Aceita(ConvocacaoNaAnalise linha) =>
        (BancaId is null || linha.BancaId == BancaId) && (Situacao is null || linha.Situacao == Situacao);

    /// <summary>O que a continuação de uma página precisa repetir.</summary>
    internal IEnumerable<string?> Forma() =>
        [ChamadaId?.ToString("D"), Situacao?.Codigo(), BancaId?.ToString("D"), Modalidade, Curso, CidadeDoLocalDeOferta];

    private static bool Coincide(string? pedido, string daConvocacao) =>
        pedido is null || string.Equals(pedido, daConvocacao, StringComparison.Ordinal);
}

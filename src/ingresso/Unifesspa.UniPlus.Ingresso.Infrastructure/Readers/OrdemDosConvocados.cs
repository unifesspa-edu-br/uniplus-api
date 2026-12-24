namespace Unifesspa.UniPlus.Ingresso.Infrastructure.Readers;

using Domain.Interfaces;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;

/// <summary>A ordem das convocações: código da oferta, modalidade, posição e, no empate, o identificador.</summary>
internal static class OrdemDosConvocados
{
    public static KeysetSort<ConvocadoDaChamada> Ordem { get; } = new(
        [
            KeysetSortColumn<ConvocadoDaChamada>.For("codigoDaOferta", c => c.CodigoDaOferta, c => c.CodigoDaOferta),
            KeysetSortColumn<ConvocadoDaChamada>.For("modalidade", c => c.ModalidadeCodigo, c => c.ModalidadeCodigo),
            KeysetSortColumn<ConvocadoDaChamada>.For("posicao", c => c.Posicao, c => NumeroDoCursor.Escrever(c.Posicao)),
        ],
        DoCursor,
        CondicoesDoFiltro.Nenhuma);

    private static ConvocadoDaChamada DoCursor(IReadOnlyList<string> partes, Guid id) => new()
    {
        Id = id,
        CodigoDaOferta = partes[0],
        ModalidadeCodigo = partes[1],
        Posicao = NumeroDoCursor.Ler(partes[2]),
    };
}

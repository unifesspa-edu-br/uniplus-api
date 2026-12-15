namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Regras.Entradas;

internal static class ListaDeConferenciaMappings
{
    internal static ListaDeConferenciaDto ToDto(this ListaDeConferencia lista) => new(lista.Id, lista.Codigo, lista.Nome, lista.Descricao, lista.Ativo,
        [.. lista.Itens.OrderBy(static item => item.Posicao).Select(ParaDto)]);

    private static ItemDaListaDto ParaDto(ItemDaListaDeConferencia item) => new(item.Chave.Valor, item.Texto, EntradaDeRegras.ParaEntrada(item.Predicado));

}

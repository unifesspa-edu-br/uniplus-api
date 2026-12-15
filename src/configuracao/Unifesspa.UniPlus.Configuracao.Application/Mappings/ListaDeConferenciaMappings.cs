namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;

internal static class ListaDeConferenciaMappings
{
    internal static ListaDeConferenciaDto ToDto(this ListaDeConferencia lista) => new(lista.Id, lista.Codigo, lista.Nome, lista.Descricao, lista.Ativo,
        [.. lista.Itens.OrderBy(static item => item.Posicao).Select(ParaDto)]);

    private static ItemDaListaDto ParaDto(ItemDaListaDeConferencia item) => new(item.Chave.Valor, item.Texto, ParaCondicoes(item.Predicado));

    private static IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? ParaCondicoes(PredicadoDnf? predicado) => predicado is null ? null :
        [.. predicado.Clausulas.Select(static clausula => (IReadOnlyList<CondicaoSobreDadoNoDocumento>)
            [.. clausula.Condicoes.Select(static c => new CondicaoSobreDadoNoDocumento(c.Dado, c.Operador.Codigo(), c.Valor))])];
}

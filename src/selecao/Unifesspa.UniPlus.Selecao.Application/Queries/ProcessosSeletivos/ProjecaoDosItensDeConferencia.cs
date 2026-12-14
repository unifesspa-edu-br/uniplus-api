namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Os itens de conferência da banca na ordem declarada, com as condições na forma que pode ser reenviada.
/// A banca sem itens não traz a lista.
/// </summary>
internal static class ProjecaoDosItensDeConferencia
{
    internal static IReadOnlyList<ItemDeConferenciaDto>? De(IEnumerable<ItemDeConferencia> itens) =>
        itens.Any() ? [.. itens.OrderBy(static item => item.Posicao).Select(static item => new ItemDeConferenciaDto(
            item.Chave.Valor, item.Texto, EntradaDeRegras.ParaEntrada(item.Predicado)))] : null;
}

namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Os itens de conferência da banca na ordem declarada, cada um com os códigos das modalidades só quando as declara. A banca sem itens
/// não traz a lista, como a que não declara modalidades.
/// </summary>
internal static class ProjecaoDosItensDeConferencia
{
    internal static IReadOnlyList<ItemDeConferenciaDto>? De(IEnumerable<ItemDeConferencia> itens) =>
        itens.Any() ? [.. itens.OrderBy(static item => item.Posicao).Select(static item => new ItemDeConferenciaDto(
            item.Chave.Valor, item.Texto, ProjecaoDasModalidadesDaBanca.Codigos(item.FiltroDeModalidadesDeclarado, item.ModalidadesDaConvocacao)))] : null;
}

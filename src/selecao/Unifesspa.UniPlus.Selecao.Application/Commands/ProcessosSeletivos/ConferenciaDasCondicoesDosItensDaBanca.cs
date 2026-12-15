namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.Text.Json;

using Domain.Entities;

using Kernel.Domain.CodigosDeContrato;
using Kernel.Results;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Confere cada comparação identificável dos itens contra o catálogo vigente.</summary>
internal static class ConferenciaDasCondicoesDosItensDaBanca
{
    public static async Task<FieldError[]> ConferirAsync(IReadOnlyList<ItemDeConferenciaInput>? itens, string campo,
        LeituraMemoizada<ProcessoSeletivo, ContextoDoCatalogo> catalogos, ProcessoSeletivo processo, CancellationToken cancellationToken)
    {
        if (itens is null || !itens.Any(static item => item.Condicoes?.Any(static alternativa => alternativa?.Count > 0) == true)) return [];
        ContextoDoCatalogo catalogo = (await catalogos.ObterAsync(processo, cancellationToken).ConfigureAwait(false))!;
        return Conferir(itens, campo, catalogo);
    }

    public static FieldError[] Conferir(IReadOnlyList<ItemDeConferenciaInput>? itens, string banca, ContextoDoCatalogo catalogo) =>
        [.. (itens ?? []).SelectMany((item, indice) => (item.Condicoes ?? [])
            .SelectMany((alternativa, clausula) => (alternativa ?? [])
                .SelectMany((condicao, posicao) => ConferirCondicao(condicao,
                    $"{banca}.itensDeConferencia[{indice}].condicoes[{clausula}][{posicao}]", catalogo))))];

    private static IEnumerable<FieldError> ConferirCondicao(CondicaoPrecondicaoInput? entrada, string campo, ContextoDoCatalogo catalogo)
    {
        if (entrada is null) return [];
        RecusaDaCondicao? recusa = PredicadoDnfValidador.ConferirPartes(entrada, 0, 0, catalogo.Vocabulario, catalogo.DominiosDinamicos);
        return recusa is null ? [] : [recusa.NaCondicao.NoCaminhoDoItem(campo)];
    }
}

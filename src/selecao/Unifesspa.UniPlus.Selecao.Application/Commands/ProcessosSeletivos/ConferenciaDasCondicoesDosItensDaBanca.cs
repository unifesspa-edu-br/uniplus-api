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
        Result<CondicaoDnf> condicao = CondicaoDnf.CriarInformada(entrada.Dado, entrada.Operador, entrada.Valor);
        if (condicao.IsFailure) return ConferirPartesIdentificaveis(entrada, campo, catalogo);
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao.Value!)]).Value!;
        return PredicadoDnfValidador.ConferirCondicoes(predicado, catalogo.Vocabulario, null, catalogo.DominiosDinamicos)
            .Select(recusa => recusa.NaCondicao.NoCaminhoDoItem(campo));
    }

    private static IEnumerable<FieldError> ConferirPartesIdentificaveis(CondicaoPrecondicaoInput entrada, string campo, ContextoDoCatalogo catalogo)
    {
        if (string.IsNullOrWhiteSpace(entrada.Dado)) return [];
        bool operadorConhecido = CatalogoDe<Operador>.TentarObter(entrada.Operador, out Operador operador);
        if (!operadorConhecido) operador = Operador.Igual;
        JsonElement valor = operador is Operador.AlgumDe or Operador.NenhumDe
            ? JsonSerializer.SerializeToElement(Array.Empty<string>()) : JsonSerializer.SerializeToElement(0);
        Result<CondicaoDnf> condicao = CondicaoDnf.Criar(entrada.Dado, operador, valor);
        if (condicao.IsFailure) return [];
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao.Value!)]).Value!;
        return PredicadoDnfValidador.ConferirCondicoes(predicado, catalogo.Vocabulario, null, catalogo.DominiosDinamicos)
            .Select(static recusa => recusa.NaCondicao)
            .Where(recusa => recusa.Field == CondicaoDnf.CampoDado || (operadorConhecido && recusa.Field == CondicaoDnf.CampoOperador))
            .Select(recusa => recusa.NoCaminhoDoItem(campo));
    }
}

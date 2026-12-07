namespace Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reúne as recusas dos anexos na ordem apresentada ao cliente.</summary>
public static class RecusasDaListaDeAnexosDoEdital
{
    public static IReadOnlyList<FieldError> DoNome(DocumentoAPublicar? documento, string? nome, int posicao) =>
        AnexoDoEdital.RecusaDoNome(documento, nome) is { } recusa
            ? [new FieldError(CamposDosAnexosDoEdital.Nome(posicao), recusa)] : [];

    public static IReadOnlyList<FieldError> Reunir(
        IReadOnlyList<AnexoSolicitadoDoEdital> pedidos,
        Func<AnexoSolicitadoDoEdital, int, IEnumerable<FieldError>> recusasDoAnexo)
    {
        ArgumentNullException.ThrowIfNull(pedidos);
        ArgumentNullException.ThrowIfNull(recusasDoAnexo);
        return
        [
            .. AnexoDoEdital.RecusaDaQuantidade(pedidos.Count) is { } quantidade
                ? new[] { new FieldError(CamposDosAnexosDoEdital.Anexos, quantidade) } : [],
            .. pedidos.SelectMany(recusasDoAnexo),
            .. AnexoDoEdital.PosicoesRepetidas([.. pedidos.Select(static pedido => pedido.DocumentoId)])
                .Select(static posicao => new FieldError(CamposDosAnexosDoEdital.DocumentoId(posicao), AnexoDoEdital.DocumentoRepetido)),
        ];
    }
}

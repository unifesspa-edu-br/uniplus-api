namespace Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;

using Entities;

using Enums;

using Errors;

using Unifesspa.UniPlus.Kernel.Results;

using ValueObjects;

/// <summary>Confere e guarda a apresentação dos anexos ainda não publicados de um processo.</summary>
public sealed class ListaDeAnexosDoEdital
{
    private static readonly DomainError ListaIncompleta = new(
        AnexoDoEditalErrorCodes.ListaIncompleta,
        "A lista enviada não inclui todos os anexos disponíveis. Inclua todos os anexos e envie novamente.");

    private readonly IReadOnlyList<DocumentoAPublicar> _documentos;

    public ListaDeAnexosDoEdital(IReadOnlyList<DocumentoAPublicar> documentos)
    {
        ArgumentNullException.ThrowIfNull(documentos);
        _documentos = [.. documentos.Where(static d => d.Finalidade == FinalidadeDoDocumento.AnexoDoEdital)];
    }

    public Result DefinirOrdemENomes(IReadOnlyList<AnexoSolicitadoDoEdital> pedidos)
    {
        ArgumentNullException.ThrowIfNull(pedidos);
        pedidos = [.. pedidos.Select(static pedido => pedido ?? new AnexoSolicitadoDoEdital(null, null))];
        FieldError[] recusas = [.. Recusas(pedidos)];
        if (recusas.Length > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        GuardarApresentacoes(pedidos);
        return Result.Success();
    }

    private void GuardarApresentacoes(IReadOnlyList<AnexoSolicitadoDoEdital> pedidos)
    {
        for (int posicao = 0; posicao < pedidos.Count; posicao++)
        {
            DocumentoAPublicar documento = _documentos.First(d => d.Id == pedidos[posicao].DocumentoId);
            documento.DefinirApresentacaoNoEdital(posicao + 1, pedidos[posicao].Nome);
        }
    }

    private IEnumerable<FieldError> Recusas(IReadOnlyList<AnexoSolicitadoDoEdital> pedidos) =>
        [.. RecusasDaListaDeAnexosDoEdital.Reunir(pedidos, _documentos, RecusasDoAnexo), .. RecusasDaLista(pedidos)];

    private IEnumerable<FieldError> RecusasDoAnexo(AnexoSolicitadoDoEdital pedido, int posicao)
    {
        DocumentoAPublicar? documento = _documentos.FirstOrDefault(d => d.Id == pedido.DocumentoId);
        return
        [
            .. documento is null ? new[] { new FieldError(CamposDosAnexosDoEdital.DocumentoId(posicao), AnexoDoEdital.DocumentoNaoEncontrado) } : [],
            .. RecusasDaListaDeAnexosDoEdital.DoNome(documento, pedido.Nome, posicao),
        ];
    }

    private IEnumerable<FieldError> RecusasDaLista(IReadOnlyList<AnexoSolicitadoDoEdital> pedidos) =>
        _documentos.Any(d => !pedidos.Any(p => p.DocumentoId == d.Id)) ? [new FieldError(CamposDosAnexosDoEdital.Anexos, ListaIncompleta)] : [];
}

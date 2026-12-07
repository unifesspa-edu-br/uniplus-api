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
    [
        .. RecusasDosDocumentos(pedidos),
        .. RecusasDosNomes(pedidos),
        .. RecusasDasRepeticoes(pedidos),
        .. RecusasDaLista(pedidos),
        .. RecusasDaQuantidade(pedidos),
    ];

    private IEnumerable<FieldError> RecusasDosDocumentos(IReadOnlyList<AnexoSolicitadoDoEdital> pedidos) =>
        pedidos.Select((pedido, posicao) => (pedido, posicao))
            .Where(par => !_documentos.Any(d => d.Id == par.pedido.DocumentoId))
            .Select(par => new FieldError(CamposDosAnexosDoEdital.DocumentoId(par.posicao), AnexoDoEdital.DocumentoNaoEncontrado));

    private IEnumerable<FieldError> RecusasDosNomes(IReadOnlyList<AnexoSolicitadoDoEdital> pedidos) =>
        pedidos.Select((pedido, posicao) => (pedido, posicao))
            .Select(par => (par.posicao, par.pedido, documento: _documentos.FirstOrDefault(d => d.Id == par.pedido.DocumentoId)))
            .Where(static par => par.documento is not null)
            .Select(par => (par.posicao, erro: AnexoDoEdital.RecusaDoNome(par.documento!, par.pedido.Nome)))
            .Where(static par => par.erro is not null)
            .Select(par => new FieldError(CamposDosAnexosDoEdital.Nome(par.posicao), par.erro!));

    private static IEnumerable<FieldError> RecusasDasRepeticoes(IReadOnlyList<AnexoSolicitadoDoEdital> pedidos)
    {
        HashSet<Guid> anteriores = [];
        for (int posicao = 0; posicao < pedidos.Count; posicao++)
        {
            if (pedidos[posicao].DocumentoId is { } id && !anteriores.Add(id))
            {
                yield return new FieldError(CamposDosAnexosDoEdital.DocumentoId(posicao), AnexoDoEdital.DocumentoRepetido);
            }
        }
    }

    private static IEnumerable<FieldError> RecusasDaQuantidade(IReadOnlyList<AnexoSolicitadoDoEdital> pedidos) =>
        AnexoDoEdital.RecusaDaQuantidade(pedidos.Count) is { } recusa ? [new FieldError(CamposDosAnexosDoEdital.Anexos, recusa)] : [];

    private IEnumerable<FieldError> RecusasDaLista(IReadOnlyList<AnexoSolicitadoDoEdital> pedidos) =>
        _documentos.Any(d => !pedidos.Any(p => p.DocumentoId == d.Id)) ? [new FieldError(CamposDosAnexosDoEdital.Anexos, ListaIncompleta)] : [];
}

namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê o que cada ato mostra na consulta dos itens previstos: os documentos e a divulgação dele.</summary>
public sealed class LeituraDoQueOsAtosMostram(IDocumentoAPublicarRepository documentos, ICertameDivulgadoRepository certames)
{
    /// <summary>Devolve como mostrar um ato. Só se leem os documentos referenciados pelos atos informados.</summary>
    public async Task<Func<AtoDoProcesso, AtoDoProcessoDto>> LerAsync(
        Guid processoSeletivoId, IEnumerable<AtoDoProcesso> atos, CancellationToken cancellationToken)
    {
        Dictionary<Guid, DocumentoAPublicar> documentosPorId = await LerDocumentosAsync(processoSeletivoId, atos, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, AtoDivulgado> divulgados = ProjecaoDosAtosDoProcesso.IndexarDivulgados(
            await certames.ObterParaLeituraAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false));
        return ato => ProjecaoDosAtosDoProcesso.Projetar(ato, documentosPorId, divulgados);
    }

    private async Task<Dictionary<Guid, DocumentoAPublicar>> LerDocumentosAsync(
        Guid processoSeletivoId, IEnumerable<AtoDoProcesso> atos, CancellationToken cancellationToken)
    {
        Guid[] ids = ProjecaoDosAtosDoProcesso.IdsDosDocumentosDe(atos);
        IReadOnlyList<DocumentoAPublicar> encontrados = ids.Length == 0
            ? []
            : await documentos.ListarDoProcessoAsync(processoSeletivoId, ids, cancellationToken).ConfigureAwait(false);
        return encontrados.ToDictionary(static d => d.Id);
    }
}

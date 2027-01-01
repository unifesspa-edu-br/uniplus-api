namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

/// <summary>Os identificadores que endereçam um arquivo da lista do resultado de uma chamada.</summary>
public sealed class RotaDoArquivoDaListaDaChamada
{
    [FromRoute(Name = "processoSeletivoId")]
    public Guid ProcessoSeletivoId { get; set; }

    [FromRoute(Name = "faseId")]
    public Guid FaseId { get; set; }

    [FromRoute(Name = "chamadaId")]
    public Guid ChamadaId { get; set; }

    [FromRoute(Name = "produtoId")]
    public Guid ProdutoId { get; set; }

    [FromRoute(Name = "documentoId")]
    public Guid DocumentoId { get; set; }

    [FromRoute(Name = "arquivoId")]
    public Guid ArquivoId { get; set; }

    internal ObterListaDaChamadaQuery Lista() => new(ProcessoSeletivoId, FaseId, ChamadaId, ProdutoId, DocumentoId);
}

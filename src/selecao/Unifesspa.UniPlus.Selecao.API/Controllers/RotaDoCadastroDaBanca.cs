namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Mvc;

/// <summary>Os identificadores que endereçam um cadastro numa banca.</summary>
public sealed class RotaDoCadastroDaBanca
{
    [FromRoute(Name = "processoSeletivoId")]
    public Guid ProcessoSeletivoId { get; set; }

    [FromRoute(Name = "faseId")]
    public Guid FaseId { get; set; }

    [FromRoute(Name = "etapaId")]
    public Guid EtapaId { get; set; }

    [FromRoute(Name = "bancaId")]
    public Guid BancaId { get; set; }

    [FromRoute(Name = "avaliacaoId")]
    public Guid AvaliacaoId { get; set; }
}

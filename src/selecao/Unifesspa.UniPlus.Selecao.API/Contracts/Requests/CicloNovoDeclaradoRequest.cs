namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Um item do edital cujo resultado preliminar já publicado, com o prazo de recurso aberto, a retificação manda publicar de
/// novo, em novo ciclo. O lugar do item é a fase ou a etapa, pela chave local: informe exatamente uma das duas.
/// </summary>
/// <param name="FaseChave">A chave local da fase em que o item está; minúscula, até 64 caracteres. Exclui <paramref name="EtapaChave"/>.</param>
/// <param name="EtapaChave">A chave local da etapa em que o item está; minúscula, até 64 caracteres. Exclui <paramref name="FaseChave"/>.</param>
/// <param name="AtoCodigo">O código do tipo de ato do item, até 60 caracteres. Obrigatório: ausente ou vazio é recusado (422).</param>
/// <param name="Papel">
/// O papel do item na publicação. Obrigatório: ausente ou desconhecido é recusado (422). O item declarado como
/// <c>DEFINITIVO</c> é recusado na conferência, porque só o resultado preliminar abre ciclo novo.
/// </param>
public sealed record CicloNovoDeclaradoRequest(
    string? FaseChave = null,
    string? EtapaChave = null,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou vazio é recusado (422).")]
    string? AtoCodigo = null,
    [property: ObrigatorioNoContrato]
    [property: AceitaCodigosDe<PapelDaPublicacaoPrevista>]
    [property: Description("Obrigatório; ausente ou desconhecido é recusado (422).")]
    string? Papel = null)
{
    internal CicloNovoNoPedido ParaComando() => new(FaseChave, EtapaChave, AtoCodigo, Papel);
}

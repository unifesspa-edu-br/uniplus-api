namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Controllers;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Corpo de <see cref="ProcessoSeletivoPublicacaoController.Publicar"/> e de
/// <see cref="RascunhosDeProcessosSeletivosController.Publicar"/> — omite o identificador (vem da rota).
/// </summary>
/// <param name="DocumentoEditalId">O documento confirmado do edital; ausente ou nulo é recusado com 422.</param>
/// <param name="Ato">Os dados que o documento declara sobre o ato; ausente ou nulo é recusado com 422.</param>
/// <param name="Anexos">
/// Os anexos do edital, na ordem em que ele os apresenta, até 20. Ausente ou vazio quando o edital não tem anexo.
/// </param>
/// <param name="PeriodoInscricaoInicio">
/// Informado só quando o processo não tem fase do cronograma que colete inscrição, e então obrigatório.
/// Quando há essa fase, o período vem da janela dela e o valor informado é recusado.
/// </param>
/// <param name="PeriodoInscricaoFim">Idem <paramref name="PeriodoInscricaoInicio"/>.</param>
public sealed record PublicarProcessoSeletivoRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    Guid? DocumentoEditalId,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    DadosDoAtoRequest? Ato,
    string? Numero = null,
    IReadOnlyList<AnexoDoEditalRequest>? Anexos = null,
    DateTimeOffset? PeriodoInscricaoInicio = null,
    DateTimeOffset? PeriodoInscricaoFim = null)
{
    /// <summary>O comando que publica o rascunho de identificador <paramref name="id"/> com o que este corpo declara do edital e do ato.</summary>
    internal PublicarRascunhoDeProcessoSeletivoCommand ParaPublicarRascunho(Guid id, PrecondicaoIfMatch precondicao) => new(
        id,
        precondicao,
        new EditalDeclarado(Numero, PeriodoInscricaoInicio, PeriodoInscricaoFim, DocumentoEditalId, MapeamentoDoAto.ParaAnexos(Anexos)),
        MapeamentoDoAto.ParaDados(Ato));
}

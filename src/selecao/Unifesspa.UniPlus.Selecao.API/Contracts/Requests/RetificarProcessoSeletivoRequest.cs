namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Controllers;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

/// <summary>
/// Corpo de <see cref="ProcessoSeletivoRetificacaoController.Retificar"/> — carrega só os
/// dados próprios da retificação. Omite <c>ProcessoSeletivoId</c> (vem da rota)
/// e não recebe id de Edital: o Edital sucedido é o vigente, resolvido no
/// servidor (a retificação endereça o agregado, não uma entidade interna).
/// </summary>
/// <param name="DocumentoEditalId">O documento confirmado do edital; ausente ou nulo é recusado com 422.</param>
/// <param name="Ato">Os dados que o documento declara sobre o ato; ausente ou nulo é recusado com 422.</param>
/// <param name="Anexos">
/// Os anexos da nova versão. Ausente mantém os da versão vigente; uma lista substitui o conjunto
/// inteiro, e a lista vazia retira todos. O anexo que continua o mesmo (mesmo documento e mesmo
/// nome) mantém a identidade; o trocado ou renomeado ganha outra. Cada versão publica os anexos nos
/// seus próprios endereços, e a versão anterior conserva os dela.
/// </param>
/// <param name="PeriodoInscricaoInicio">
/// Informado só quando o processo não tem fase do cronograma que colete inscrição, e então obrigatório.
/// Quando há essa fase, o período vem da janela dela e o valor informado é recusado.
/// </param>
/// <param name="PeriodoInscricaoFim">Idem <paramref name="PeriodoInscricaoInicio"/>.</param>
public sealed record RetificarProcessoSeletivoRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Motivo,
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
    internal RetificarProcessoSeletivoCommand ParaComando(Guid id) => new(
        id, Motivo, Numero, PeriodoInscricaoInicio, PeriodoInscricaoFim, DocumentoEditalId,
        MapeamentoDoAto.ParaDados(Ato), Anexos: MapeamentoDoAto.ParaAnexos(Anexos));
}

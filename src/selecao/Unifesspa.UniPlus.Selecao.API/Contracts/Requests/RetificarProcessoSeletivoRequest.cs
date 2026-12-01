namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;
using System.Text.Json;

using Controllers;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Corpo de <see cref="ProcessoSeletivoRetificacaoController.Retificar"/>: o documento inteiro da configuração e os dados
/// próprios da retificação. Omite <c>ProcessoSeletivoId</c> (vem da rota) e não recebe id de Edital: o Edital sucedido é o
/// vigente, resolvido no servidor (a retificação endereça o agregado, não uma entidade interna).
/// </summary>
/// <param name="DocumentoEditalId">O documento confirmado do edital; ausente ou nulo é recusado com 422.</param>
/// <param name="Ato">Os dados que o documento declara sobre o ato; ausente ou nulo é recusado com 422.</param>
/// <param name="Anexos">
/// Os anexos da nova versão. Ausente mantém os da versão atual do processo; uma lista substitui o conjunto
/// inteiro, e a lista vazia retira todos. O anexo que continua o mesmo (mesmo documento e mesmo
/// nome) mantém a identidade; o trocado ou renomeado ganha outra. Cada versão publica os anexos nos
/// seus próprios endereços, e a versão anterior conserva os dela.
/// </param>
/// <param name="PeriodoInscricaoInicio">
/// Informado só quando o processo não tem fase do cronograma que colete inscrição, e então obrigatório.
/// Quando há essa fase, o período vem do período dela e o valor informado é recusado.
/// </param>
/// <param name="PeriodoInscricaoFim">Idem <paramref name="PeriodoInscricaoInicio"/>.</param>
/// <remarks>
/// <c>ciclosNovos</c> fica no nível do pedido, ao lado de <c>configuracao</c> e <c>motivo</c>, e nunca dentro do documento: cada
/// retificação declara só os ciclos que ela abre. <c>configuracao</c> é o documento que a exportação da versão atual do processo entrega, com as alterações que a pessoa fez; é obrigatório.
/// Hoje a retificação só aceita mudar o início e o fim de fases e de etapas.
/// </remarks>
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
    /// <summary>O documento inteiro da configuração; ausente ou nulo é recusado (422).</summary>
    [ObrigatorioNoContrato]
    [Description("Obrigatório; ausente ou nulo é recusado (422). O documento da exportação da versão atual do processo, com as alterações.")]
    public JsonElement? Configuracao { get; init; }

    /// <summary>
    /// Os itens cujo resultado preliminar já publicado, com o prazo de recurso aberto, esta retificação manda publicar de novo em
    /// novo ciclo. Ausente ou vazio é nenhum ciclo novo; até 100 itens. Cada item informa exatamente uma chave de lugar, a da fase
    /// ou a da etapa. O pedido que muda o prazo de modo a exigir novo ciclo e não o declara é recusado com
    /// <c>uniplus.selecao.retificacao.ciclo_novo_nao_declarado</c>; o item declarado sem preliminar publicado e aberto, ou
    /// declarado como definitivo, ou que não existe na versão publicada, é recusado em <c>ciclosNovos[i]</c> com
    /// <c>uniplus.selecao.retificacao.ciclo_novo_de_item_sem_preliminar_aberto</c> (422).
    /// </summary>
    [Description("Opcional; ausente é o mesmo que vazio. Os ciclos abertos por esta retificação, até 100; cada item informa exatamente uma chave de lugar, a da fase ou a da etapa. Recusas (422): uniplus.selecao.retificacao.ciclo_novo_nao_declarado e uniplus.selecao.retificacao.ciclo_novo_de_item_sem_preliminar_aberto.")]
    public IReadOnlyList<CicloNovoDeclaradoRequest>? CiclosNovos { get; init; }

    internal RetificarProcessoSeletivoCommand ParaComando(Guid id, PrecondicaoIfMatch precondicao) => new(
        id,
        precondicao,
        Configuracao?.GetRawText(),
        Motivo,
        new EditalDeclarado(Numero, PeriodoInscricaoInicio, PeriodoInscricaoFim, DocumentoEditalId, MapeamentoDoAto.ParaAnexos(Anexos)),
        MapeamentoDoAto.ParaDados(Ato),
        CiclosNovos?.Select(static ciclo => ciclo?.ParaComando()).ToList());
}

namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;
using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Documento e valores a conferir antes do envio da retificação.</summary>
/// <param name="Configuracao">O documento inteiro da configuração exportada, com as alterações.</param>
/// <param name="CiclosNovos">Os ciclos declarados para a retificação, até 100 itens.</param>
/// <param name="PeriodoInscricaoInicio">
/// Informado só quando o processo não tem fase do cronograma que colete inscrição, e então obrigatório.
/// Quando há essa fase, o período vem do período dela e o valor informado é recusado.
/// </param>
/// <param name="PeriodoInscricaoFim">Obrigatório somente quando não há fase que receba inscrições; caso contrário, é recusado.</param>
/// <param name="Ato">Tipo do ato a conferir, quando informado.</param>
public sealed record AnalisarRetificacaoRequest(
    JsonElement Configuracao,
    IReadOnlyList<CicloNovoDeclaradoRequest>? CiclosNovos = null,
    [property: Description("Obrigatório somente sem fase que colete inscrição; com essa fase, o valor informado é recusado.")]
    DateTimeOffset? PeriodoInscricaoInicio = null,
    [property: Description("Obrigatório somente sem fase que colete inscrição; com essa fase, o valor informado é recusado.")]
    DateTimeOffset? PeriodoInscricaoFim = null,
    AtoDaAnaliseRequest? Ato = null)
{
    /// <summary>Os anexos do edital a conferir, quando informados.</summary>
    /// <remarks>
    /// Sem o bloco ou com o bloco nulo, os anexos não são conferidos. Com o bloco presente, <c>anexos</c> ausente ou nulo mantém a
    /// lista em vigor, e a lista informada é a lista nova, vazia para retirar todos. As recusas usam os campos do envio:
    /// <c>anexos</c>, <c>anexos[i].nome</c> e <c>anexos[i].documentoId</c>.
    /// </remarks>
    [Description("Sem o bloco ou nulo, não confere anexos; com o bloco, anexos ausente ou nulo mantém a lista em vigor, e anexos com itens é a lista nova, vazia para retirar todos. As recusas usam os campos do envio: anexos, anexos[i].nome e anexos[i].documentoId.")]
    public EditalDaAnaliseRequest? Edital { get; init; }

    internal AnalisarRetificacaoQuery ParaConsulta(Guid id, PrecondicaoIfMatch precondicao) => new(
        id, precondicao, Configuracao, CiclosNovos?.Select(static ciclo => ciclo?.ParaComando()).ToList(),
        PeriodoInscricaoInicio, PeriodoInscricaoFim, Ato?.TipoAtoCodigo)
    {
        Edital = Edital?.ParaConsulta(),
    };
}

/// <summary>Tipo do ato informado para a análise.</summary>
public sealed record AtoDaAnaliseRequest(string? TipoAtoCodigo);

/// <summary>Os anexos do edital a conferir na análise.</summary>
public sealed record EditalDaAnaliseRequest(IReadOnlyList<AnexoDoEditalRequest>? Anexos = null)
{
    internal EditalDaAnalise ParaConsulta() => new(Anexos?.Select(static anexo =>
        anexo is null ? new AnexoSolicitadoDoEdital(null, null) : new AnexoSolicitadoDoEdital(anexo.DocumentoId, anexo.Nome)).ToList());
}

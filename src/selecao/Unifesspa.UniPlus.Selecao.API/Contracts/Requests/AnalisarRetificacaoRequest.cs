namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;
using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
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
    internal AnalisarRetificacaoQuery ParaConsulta(Guid id, PrecondicaoIfMatch precondicao) => new(
        id, precondicao, Configuracao, CiclosNovos?.Select(static ciclo => ciclo?.ParaComando()).ToList(),
        PeriodoInscricaoInicio, PeriodoInscricaoFim, Ato?.TipoAtoCodigo);
}

/// <summary>Tipo do ato informado para a análise.</summary>
public sealed record AtoDaAnaliseRequest(string? TipoAtoCodigo);

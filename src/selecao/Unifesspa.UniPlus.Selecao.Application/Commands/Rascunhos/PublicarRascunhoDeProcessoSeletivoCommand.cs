namespace Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;

using Kernel.Results;

using ProcessosSeletivos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Publica o rascunho: o processo nasce com o identificador do rascunho e a configuração do documento dele, e a versão 1 é congelada.
/// O documento da configuração não vem no comando: é o do rascunho, lido sob a trava da linha. O ator nunca é dado do comando.
/// </summary>
/// <param name="Id">O identificador do rascunho, que passa a ser o do processo.</param>
/// <param name="Precondicao">O <c>If-Match</c> decodificado: a revisão do rascunho que a pessoa viu.</param>
/// <param name="Edital">O número, o período de inscrição, o documento confirmado e os anexos do edital.</param>
/// <param name="Ato">Os dados que o documento declara sobre o ato; a ausência é recusada na conferência do ato.</param>
public sealed record PublicarRascunhoDeProcessoSeletivoCommand(
    Guid Id, PrecondicaoIfMatch Precondicao, EditalDeclarado Edital, DadosDoAto? Ato) : ICommand<Result>;

namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// Confere uma página das convocações com formulário enviado e pede o encaminhamento das que já têm banca pronta para uma análise que
/// ainda espera.
/// </summary>
/// <param name="DepoisDaConvocacaoId">A última convocação da página anterior; nula na primeira página.</param>
public sealed record ConferirEncaminhamentosPendentesCommand(Guid? DepoisDaConvocacaoId) : ICommand<PaginaDeEnviosConferida>;

/// <param name="UltimaConvocacaoId">De onde a página seguinte continua; nula quando não há outra.</param>
public sealed record PaginaDeEnviosConferida(Guid? UltimaConvocacaoId);

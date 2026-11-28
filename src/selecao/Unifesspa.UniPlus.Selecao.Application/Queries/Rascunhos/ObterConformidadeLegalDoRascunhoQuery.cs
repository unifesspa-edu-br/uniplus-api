namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// A conformidade legal do rascunho, calculada sobre o documento dele pelo mesmo caminho da consulta do processo gravado.
/// </summary>
/// <param name="Id">O identificador do rascunho.</param>
/// <param name="DataReferencia">
/// O dia em que se pergunta quais obrigatoriedades estavam em vigor. Sem ele, vale o dia que a publicação usaria, tirado da fase que
/// coleta inscrição.
/// </param>
public sealed record ObterConformidadeLegalDoRascunhoQuery(Guid Id, DateOnly? DataReferencia = null)
    : IQuery<Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>>>;

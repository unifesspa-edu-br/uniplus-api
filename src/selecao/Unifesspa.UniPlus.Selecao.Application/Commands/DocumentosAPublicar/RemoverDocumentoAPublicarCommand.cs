namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Remove um documento que ainda não foi publicado em ato.</summary>
/// <param name="FaseId">A fase da rota, que só alcança o que foi enviado para ela; nula na rota da unidade dona do processo.</param>
public sealed record RemoverDocumentoAPublicarCommand(Guid ProcessoSeletivoId, Guid DocumentoAPublicarId, Guid? FaseId) : ICommand<Result>;

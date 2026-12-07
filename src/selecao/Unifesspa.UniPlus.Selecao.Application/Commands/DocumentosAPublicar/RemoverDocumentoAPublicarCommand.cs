namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record RemoverDocumentoAPublicarCommand(Guid ProcessoSeletivoId, Guid DocumentoAPublicarId) : ICommand<Result>;

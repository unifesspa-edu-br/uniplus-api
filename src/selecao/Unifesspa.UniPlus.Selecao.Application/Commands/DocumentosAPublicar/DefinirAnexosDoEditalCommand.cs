namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using Domain.AnexosDoEdital;

using Queries.DocumentosAPublicar;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record DefinirAnexosDoEditalCommand(Guid ProcessoSeletivoId, IReadOnlyList<AnexoSolicitadoDoEdital> Anexos)
    : ICommand<Result<AnexosDoEditalResult>>;

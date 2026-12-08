namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A lista de códigos ausente é recusada antes de buscar o dado: a validação vence a inexistência (ADR-0125).</summary>
public static class ReordenarValoresDominioCommandHandler
{
    public static Task<Result> Handle(
        ReordenarValoresDominioCommand command,
        IDadoCandidatoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result presenca = DadoCandidato.ConferirPresencaDaOrdemDosValores(command.Codigos);

        return presenca.IsFailure
            ? Task.FromResult(presenca)
            : MutacaoDoDado.AplicarAsync(
                command.DadoId, [], dado => dado.ReordenarValores(command.Codigos), repository, unitOfWork, cancellationToken);
    }
}

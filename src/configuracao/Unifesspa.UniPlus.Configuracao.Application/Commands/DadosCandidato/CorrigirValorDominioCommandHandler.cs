namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class CorrigirValorDominioCommandHandler
{
    public static Task<Result> Handle(
        CorrigirValorDominioCommand command,
        IDadoCandidatoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        return MutacaoDoDado.AplicarAsync(
            command.DadoId, DadoCandidato.RecusasDaCorrecaoDeValorQueNaoDependemDoDado(command.Descricao, command.Orientacao), dado => dado.CorrigirValor(command.Codigo, command.Descricao, command.Orientacao), repository, unitOfWork, cancellationToken);
    }
}

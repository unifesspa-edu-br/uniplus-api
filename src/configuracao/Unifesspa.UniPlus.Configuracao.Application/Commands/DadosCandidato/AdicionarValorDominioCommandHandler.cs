namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class AdicionarValorDominioCommandHandler
{
    public static Task<Result> Handle(
        AdicionarValorDominioCommand command,
        IDadoCandidatoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        return MutacaoDoDado.AplicarAsync(
            command.DadoId, [], dado => dado.AdicionarValorDominio(command.Codigo, command.Descricao, command.Ordem, ativo: true, command.Orientacao), repository, unitOfWork, cancellationToken);
    }
}

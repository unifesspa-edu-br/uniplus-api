namespace Unifesspa.UniPlus.Configuracao.Application.Commands.BaseLegalDoFada;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public static class RemoverBaseLegalDoFadaCommandHandler
{
    private const int LimiteDeProcessos = 5;

    public static async Task<Result> Handle(
        RemoverBaseLegalDoFadaCommand command, IBaseLegalDoFadaRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        BaseLegalDoFada? entity = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return entity is null
            ? Result.Failure(RecusasDaBaseLegalDoFada.NaoEncontrada())
            : await RemoverSeNaoCitadaAsync(entity, repository, reader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverSeNaoCitadaAsync(
        BaseLegalDoFada entity, IBaseLegalDoFadaRepository repository, IProcessosQueCitamCadastroReader reader,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ProcessosQueCitamCadastro processos = await reader.ListarAsync(CadastroCitadoPorProcesso.BaseLegalDoFada, entity.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        if (processos.Total > 0)
        {
            return Result.Failure(new DomainError(BaseLegalDoFadaErrorCodes.RemocaoBloqueadaPorProcessoSeletivo, MensagemDeRecusa(entity, processos)));
        }

        repository.Remover(entity);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static string MensagemDeRecusa(BaseLegalDoFada entity, ProcessosQueCitamCadastro processos) =>
        $"A base legal do FADA {entity.Codigo} não pode ser excluída porque é citada por {processos.Relacao()}.";
}

namespace Unifesspa.UniPlus.Configuracao.Application.Commands.RecursosAcessibilidade;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Recusa a exclusão de recurso citado por processo seletivo.</summary>
public static class RemoverRecursoAcessibilidadeCommandHandler
{
    private const int LimiteDeProcessos = 5;

    public static async Task<Result> Handle(
        RemoverRecursoAcessibilidadeCommand command, IRecursoAcessibilidadeRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        RecursoAcessibilidade? recurso = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return recurso is null
            ? Result.Failure(new DomainError(RecursoAcessibilidadeErrorCodes.NaoEncontrado, "Recurso de acessibilidade não encontrado."))
            : await RemoverSeNaoCitadoAsync(recurso, repository, reader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverSeNaoCitadoAsync(
        RecursoAcessibilidade recurso, IRecursoAcessibilidadeRepository repository, IProcessosQueCitamCadastroReader reader,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ProcessosQueCitamCadastro processos = await reader.ListarAsync(CadastroCitadoPorProcesso.RecursoDeAtendimento, recurso.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        if (processos.Total > 0)
        {
            return Result.Failure(new DomainError(RecursoAcessibilidadeErrorCodes.RemocaoBloqueadaPorProcessoSeletivo, MensagemDeRecusa(recurso, processos)));
        }

        repository.Remover(recurso);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static string MensagemDeRecusa(RecursoAcessibilidade recurso, ProcessosQueCitamCadastro processos) =>
        $"O recurso de atendimento {recurso.Codigo.Valor} não pode ser excluído porque é citado por {processos.Relacao()}.";
}

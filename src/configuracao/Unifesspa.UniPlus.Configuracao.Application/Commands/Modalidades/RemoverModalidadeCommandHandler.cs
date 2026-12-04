namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Recusa a exclusão de modalidade legal fixa, referenciada por outra modalidade viva ou citada por processo seletivo.</summary>
public static class RemoverModalidadeCommandHandler
{
    private const int LimiteDeProcessos = 5;

    public static async Task<Result> Handle(
        RemoverModalidadeCommand command, IModalidadeRepository repository, IProcessosQueCitamCadastroReader reader,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Modalidade? modalidade = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return modalidade is null
            ? Result.Failure(new DomainError(ModalidadeErrorCodes.NaoEncontrada, "Modalidade de concorrência não encontrada."))
            : await RemoverSePermitidoAsync(modalidade, repository, reader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverSePermitidoAsync(
        Modalidade modalidade, IModalidadeRepository repository, IProcessosQueCitamCadastroReader reader,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        List<FieldError> recusas = [];
        if (modalidade.Codigo.EhLegalFixa)
        {
            recusas.Add(new FieldError(null, new DomainError(ModalidadeErrorCodes.RemocaoBloqueadaCodigoProtegido,
                "Esta modalidade pertence ao catálogo legal fixo e não pode ser removida.")));
        }

        await AcrescentarReferenciasAsync(modalidade, repository, reader, recusas, cancellationToken).ConfigureAwait(false);
        if (recusas.Count > 0) return Result.ValidationFailure(recusas);
        repository.Remover(modalidade);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static async Task AcrescentarReferenciasAsync(
        Modalidade modalidade, IModalidadeRepository repository, IProcessosQueCitamCadastroReader reader,
        List<FieldError> recusas, CancellationToken cancellationToken)
    {
        if (await repository.EhReferenciadaPorOutraModalidadeVivaAsync(modalidade.Codigo.Valor, modalidade.Id, cancellationToken).ConfigureAwait(false))
        {
            recusas.Add(new FieldError(null, new DomainError(ModalidadeErrorCodes.RemocaoBloqueadaPorReferencia,
                "Não é possível remover uma modalidade referenciada por outra modalidade viva "
                + "(como origem de composição, destino, par ou modalidade final do remanejamento).")));
        }

        await AcrescentarProcessosAsync(modalidade, reader, recusas, cancellationToken).ConfigureAwait(false);
    }

    private static async Task AcrescentarProcessosAsync(
        Modalidade modalidade, IProcessosQueCitamCadastroReader reader, List<FieldError> recusas, CancellationToken cancellationToken)
    {
        ProcessosQueCitamCadastro processos = await reader.ListarAsync(CadastroCitadoPorProcesso.Modalidade, modalidade.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        if (processos.Total > 0)
        {
            recusas.Add(new FieldError(null, new DomainError(ModalidadeErrorCodes.RemocaoBloqueadaPorProcessoSeletivo,
                $"A modalidade {modalidade.Codigo.Valor} não pode ser excluída porque é citada por {processos.Relacao()}.")));
        }
    }
}

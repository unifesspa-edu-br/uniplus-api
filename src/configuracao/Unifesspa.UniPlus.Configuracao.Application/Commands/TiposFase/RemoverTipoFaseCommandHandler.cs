namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposFase;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Recusa a remoção de tipo de fase citado por processo seletivo não excluído.</summary>
public static class RemoverTipoFaseCommandHandler
{
    private const int LimiteDeProcessos = 5;

    public static async Task<Result> Handle(
        RemoverTipoFaseCommand command, ITipoFaseRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        TipoFase? fase = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return fase is null
            ? Result.Failure(new DomainError(TipoFaseErrorCodes.NaoEncontrado, "Tipo de fase não encontrado."))
            : await RemoverSeNaoCitadoAsync(fase, repository, reader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverSeNaoCitadoAsync(
        TipoFase fase, ITipoFaseRepository repository, IProcessosQueCitamCadastroReader reader,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ProcessosQueCitamCadastro processos = await reader.ListarAsync(CadastroCitadoPorProcesso.TipoDeFase, fase.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        if (processos.Total > 0)
        {
            return Result.Failure(new DomainError(TipoFaseErrorCodes.RemocaoBloqueadaPorProcessoSeletivo, MensagemDeRecusa(fase, processos)));
        }

        repository.Remover(fase);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static string MensagemDeRecusa(TipoFase fase, ProcessosQueCitamCadastro processos) =>
        $"O tipo de fase {fase.Codigo} não pode ser excluído porque é citado por {processos.Relacao()}.";
}

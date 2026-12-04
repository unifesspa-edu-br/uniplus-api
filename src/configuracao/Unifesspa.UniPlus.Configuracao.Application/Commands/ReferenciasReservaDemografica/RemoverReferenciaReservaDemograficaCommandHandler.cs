namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ReferenciasReservaDemografica;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Recusa a exclusão de referência citada por processo seletivo não excluído.</summary>
public static class RemoverReferenciaReservaDemograficaCommandHandler
{
    private const int LimiteDeProcessos = 5;

    public static async Task<Result> Handle(
        RemoverReferenciaReservaDemograficaCommand command, IReferenciaReservaDemograficaRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ReferenciaReservaDemografica? referencia = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return referencia is null
            ? Result.Failure(new DomainError(ReferenciaReservaDemograficaErrorCodes.NaoEncontrada, "Referência de reserva demográfica não encontrada."))
            : await RemoverSeNaoCitadaAsync(referencia, repository, reader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverSeNaoCitadaAsync(
        ReferenciaReservaDemografica referencia, IReferenciaReservaDemograficaRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ProcessosQueCitamCadastro processos = await reader.ListarAsync(CadastroCitadoPorProcesso.ReferenciaDemografica, referencia.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        if (processos.Total > 0)
        {
            return Result.Failure(new DomainError(ReferenciaReservaDemograficaErrorCodes.RemocaoBloqueadaPorProcessoSeletivo, MensagemDeRecusa(referencia, processos)));
        }

        repository.Remover(referencia);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static string MensagemDeRecusa(ReferenciaReservaDemografica referencia, ProcessosQueCitamCadastro processos) =>
        $"A referência demográfica {referencia.CensoReferencia} não pode ser excluída porque é citada por {processos.Relacao()}.";
}

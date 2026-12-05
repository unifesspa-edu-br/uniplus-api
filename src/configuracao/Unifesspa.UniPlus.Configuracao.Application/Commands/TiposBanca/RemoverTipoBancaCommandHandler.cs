namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposBanca;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Recusa a exclusão quando um processo seletivo não excluído cita o tipo de banca (ADR-0061, emenda de 2026-12-04).</summary>
public static class RemoverTipoBancaCommandHandler
{
    private const int LimiteDeProcessos = 5;

    public static async Task<Result> Handle(
        RemoverTipoBancaCommand command, ITipoBancaRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        TipoBanca? tipo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return tipo is null
            ? Result.Failure(new DomainError(TipoBancaErrorCodes.NaoEncontrado, "Tipo de banca não encontrado."))
            : await RemoverSeNaoCitadoAsync(tipo, repository, reader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverSeNaoCitadoAsync(
        TipoBanca tipo, ITipoBancaRepository repository, IProcessosQueCitamCadastroReader reader,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ProcessosQueCitamCadastro processos = await reader.ListarAsync(CadastroCitadoPorProcesso.TipoDeBanca, tipo.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        if (processos.Total > 0)
        {
            return Result.Failure(new DomainError(TipoBancaErrorCodes.RemocaoBloqueadaPorProcessoSeletivo, MensagemDeRecusa(tipo, processos)));
        }

        repository.Remover(tipo);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static string MensagemDeRecusa(TipoBanca tipo, ProcessosQueCitamCadastro processos) =>
        $"O tipo de banca {tipo.Codigo.Codigo()} não pode ser excluído porque é citado por {processos.Relacao()}. Retire a citação dos processos ou aguarde sua exclusão antes de tentar novamente.";
}

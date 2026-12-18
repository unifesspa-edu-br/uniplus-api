namespace Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Recusa (409) quando algum processo seletivo não excluído cita a oferta na distribuição de vagas:
/// a identidade da oferta decide no processo (ADR-0061, emenda de 2026-12-04).
/// </summary>
public static class RemoverOfertaCursoCommandHandler
{
    private const int LimiteDeProcessos = 5;

    public static async Task<Result> Handle(
        RemoverOfertaCursoCommand command, IOfertaCursoRepository repository,
        IProcessosQueCitamCadastroReader reader, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        OfertaCurso? oferta = await repository.ObterParaRemocaoAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return oferta is null
            ? Result.Failure(new DomainError(OfertaCursoErrorCodes.NaoEncontrada, "Oferta de curso não encontrada."))
            : await RemoverSeNaoCitadaAsync(oferta, repository, reader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> RemoverSeNaoCitadaAsync(
        OfertaCurso oferta, IOfertaCursoRepository repository, IProcessosQueCitamCadastroReader reader,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ProcessosQueCitamCadastro processos = await reader.ListarAsync(CadastroCitadoPorProcesso.OfertaDeCurso, oferta.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        if (processos.Total > 0)
        {
            return Result.Failure(new DomainError(OfertaCursoErrorCodes.RemocaoBloqueadaPorProcessoSeletivo, MensagemDeRecusa(oferta, processos)));
        }

        repository.Remover(oferta);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static string MensagemDeRecusa(OfertaCurso oferta, ProcessosQueCitamCadastro processos) =>
        $"A oferta de curso {oferta.Codigo} não pode ser excluída porque é citada por {processos.Relacao()}.";
}

namespace Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtualizarOfertaCursoCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarOfertaCursoCommand command, IOfertaCursoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result validada = OfertaCurso.ValidarDeclaracao(command.Declaracao());
        OfertaCurso? oferta = await repository.ObterParaMutacaoAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (oferta is null)
            return RecusasDoCadastro.RegistroNaoEncontrado(validada.Errors, new DomainError(OfertaCursoErrorCodes.NaoEncontrada, "Oferta de curso não encontrada."));

        FieldError[] emUso = await CodigoDaOfertaEmUso.ConsultarAsync(command.Codigo, command.Id, repository, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas = [.. validada.Errors, .. oferta.ConferirLimiteDasTurmas(command.VagasAnuaisAutorizadas), .. emUso];
        return recusas.Length > 0 ? Result.ValidationFailure(recusas)
            : await AtualizarAsync(oferta, command.Declaracao(), unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarAsync(
        OfertaCurso oferta, DeclaracaoDaOfertaDeCurso declaracao, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result atualizada = oferta.Atualizar(declaracao);

        return atualizada.IsFailure
            ? atualizada
            : await SalvarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> SalvarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception exception) when (CodigoDaOfertaEmUso.ViolaOIndice(exception))
        {
            // Sem descartar, a atualização continua rastreada e o SaveChanges do outbox a repete fora deste catch (500 em vez de 409).
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.ValidationFailure([CodigoDaOfertaEmUso.NoCampo()]);
        }
    }
}

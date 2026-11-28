namespace Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="AtualizarOfertaCursoCommand"/>. Só toca os atributos editáveis — curso, local e unidade ofertante são
/// imutáveis (o agregado nem expõe a mutação). Valida a declaração ANTES de buscar a oferta por Id — validação
/// sempre vence 404 — e soma a ela o código em uso por outra oferta viva, por último (422 com todas as recusas); o código em uso
/// sozinho é 409 no campo do código, e a corrida pelo índice único parcial sai no mesmo 409.
/// </summary>
public static class AtualizarOfertaCursoCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarOfertaCursoCommand command, IOfertaCursoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result validada = OfertaCurso.ValidarDeclaracao(command.Declaracao());
        FieldError[] emUso = await CodigoDaOfertaEmUso.ConsultarAsync(command.Codigo, command.Id, repository, cancellationToken).ConfigureAwait(false);

        return validada.IsFailure
            ? Result.ValidationFailure([.. validada.Errors, .. emUso])
            : await AtualizarExistenteAsync(command, emUso, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    // O código em uso é a última recusa, e sozinha mantém o status de conflito; a oferta que não existe vence o conflito.
    private static async Task<Result> AtualizarExistenteAsync(
        AtualizarOfertaCursoCommand command, FieldError[] emUso, IOfertaCursoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        OfertaCurso? oferta = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);

        return oferta is null
            ? Result.Failure(new DomainError(OfertaCursoErrorCodes.NaoEncontrada, "Oferta de curso não encontrada."))
            : emUso.Length > 0
                ? Result.ValidationFailure(emUso)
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

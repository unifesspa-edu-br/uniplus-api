namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class CriarTurmaDeIngressoCommandHandler
{
    public static async Task<Result<Guid>> Handle(CriarTurmaDeIngressoCommand command, IOfertaCursoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        OfertaCurso? oferta = await repository.ObterParaMutacaoAsync(command.OfertaId, cancellationToken).ConfigureAwait(false);
        if (oferta is null)
            return Result<Guid>.ValidationFailure([.. OfertaCurso.ValidarTurma(command.Declaracao).Errors, new(null, new DomainError(OfertaCursoErrorCodes.NaoEncontrada, "Oferta de curso não encontrada."))]);
        Result<Guid> resultado = oferta.IncluirTurma(command.Declaracao);
        if (resultado.IsFailure)
            return resultado;
        repository.AdicionarTurma(oferta.TurmasDeIngresso.Single(t => t.Id == resultado.Value));
        return await SalvarAsync(resultado, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> SalvarAsync(Result<Guid> resultado, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return resultado;
        }
        catch (Exception excecao) when (ConflitoDeTurmaNoBanco.Recusa(excecao) is not null)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<Guid>.ValidationFailure([ConflitoDeTurmaNoBanco.Recusa(excecao)!]);
        }
    }
}

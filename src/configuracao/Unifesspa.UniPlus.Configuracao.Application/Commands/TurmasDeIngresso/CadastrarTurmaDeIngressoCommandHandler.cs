namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="CadastrarTurmaDeIngressoCommand"/>: carrega a oferta já travada, com as turmas que as transações
/// anteriores confirmaram, e deixa a oferta conferir os seis campos e as regras contra as outras turmas. Oferta inexistente
/// ou excluída é a última recusa, depois das de campo (as conferências contra as outras turmas não rodam sem a oferta).
/// </summary>
public static class CadastrarTurmaDeIngressoCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CadastrarTurmaDeIngressoCommand command, IOfertaCursoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        OfertaCurso? oferta = await repository.ObterComTurmasParaAlterarAsync(command.OfertaCursoId, cancellationToken).ConfigureAwait(false);
        if (oferta is null)
        {
            return OfertaInexistente(command);
        }

        Result<TurmaDeIngresso> cadastrada = oferta.CadastrarTurmaDeIngresso(command.Dados.Declaracao());
        return cadastrada.IsFailure
            ? Result<Guid>.ValidationFailure(cadastrada.Errors)
            : await SalvarAsync(cadastrada.Value!.Id, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static Result<Guid> OfertaInexistente(CadastrarTurmaDeIngressoCommand command) =>
        Result<Guid>.ValidationFailure(RecusasDoCadastro
            .RegistroNaoEncontrado(TurmaDeIngresso.ValidarDeclaracao(command.Dados.Declaracao()).Errors, RecusasDaOfertaCurso.NaoEncontrada()).Errors);

    private static async Task<Result<Guid>> SalvarAsync(Guid turmaId, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result resultado = await GravacaoDoCadastro.SalvarTraduzindoCorridaNoCampoAsync(
            unitOfWork, TurmaDeIngressoRepetida.Recusa, cancellationToken).ConfigureAwait(false);
        return resultado.IsFailure ? Result<Guid>.ValidationFailure(resultado.Errors) : Result<Guid>.Success(turmaId);
    }
}

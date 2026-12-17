namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="AlterarTurmaDeIngressoCommand"/>: mesma trava e mesmas conferências do cadastro, desconsiderando a
/// própria turma. Oferta inexistente ou excluída é a última recusa depois das de campo; turma inexistente ou de outra oferta
/// é a última recusa depois das conferências contra as outras turmas.
/// </summary>
public static class AlterarTurmaDeIngressoCommandHandler
{
    public static async Task<Result> Handle(
        AlterarTurmaDeIngressoCommand command, IOfertaCursoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        OfertaCurso? oferta = await repository.ObterComTurmasParaAlterarAsync(command.OfertaCursoId, cancellationToken).ConfigureAwait(false);
        if (oferta is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(
                TurmaDeIngresso.ValidarDeclaracao(command.Dados.Declaracao()).Errors, RecusasDaOfertaCurso.NaoEncontrada());
        }

        Result alterada = oferta.AlterarTurmaDeIngresso(command.TurmaId, command.Dados.Declaracao());

        return alterada.IsFailure ? alterada : await GravacaoDoCadastro.SalvarTraduzindoCorridaNoCampoAsync(unitOfWork, TurmaDeIngressoRepetida.Recusa, cancellationToken).ConfigureAwait(false);
    }

}

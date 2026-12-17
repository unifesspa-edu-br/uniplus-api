namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Exclui a turma de ingresso da oferta (exclusão física); o número e o nome voltam a ficar livres.</summary>
public sealed record ExcluirTurmaDeIngressoCommand(Guid OfertaCursoId, Guid TurmaId) : ICommand<Result>;

namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record CriarTurmaDeIngressoCommand(Guid OfertaId, DeclaracaoDaTurmaDeIngresso Declaracao) : ICommand<Result<Guid>>;
public sealed record AlterarTurmaDeIngressoCommand(Guid OfertaId, Guid TurmaId, DeclaracaoDaTurmaDeIngresso Declaracao) : ICommand<Result>;
public sealed record ExcluirTurmaDeIngressoCommand(Guid OfertaId, Guid TurmaId) : ICommand<Result>;

namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Substitui a turma de ingresso inteira: os seis campos novos valem no lugar dos que a turma tinha.</summary>
public sealed record AlterarTurmaDeIngressoCommand(Guid OfertaCursoId, Guid TurmaId, DadosDaTurmaDeIngresso Dados) : ICommand<Result>;

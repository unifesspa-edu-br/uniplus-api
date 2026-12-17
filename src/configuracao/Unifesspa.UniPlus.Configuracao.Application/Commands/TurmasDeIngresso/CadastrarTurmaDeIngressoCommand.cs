namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TurmasDeIngresso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Cadastra uma turma de ingresso na oferta de curso. A oferta vem do endereço do pedido; o corpo traz só os seis campos da
/// turma (<see cref="DadosDaTurmaDeIngresso"/>). Devolve o identificador da turma.
/// </summary>
public sealed record CadastrarTurmaDeIngressoCommand(Guid OfertaCursoId, DadosDaTurmaDeIngresso Dados) : ICommand<Result<Guid>>;

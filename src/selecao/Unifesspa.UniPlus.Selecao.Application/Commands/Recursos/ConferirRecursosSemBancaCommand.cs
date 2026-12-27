namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Confere uma página dos recursos que esperam banca, depois do julgamento informado.</summary>
public sealed record ConferirRecursosSemBancaCommand(Guid? DepoisDoJulgamentoId) : ICommand<PaginaDeRecursosConferida>;

/// <param name="UltimoJulgamentoId">A posição da página seguinte; nula quando não há outra.</param>
public sealed record PaginaDeRecursosConferida(Guid? UltimoJulgamentoId);

/// <summary>Pede o encaminhamento de um recurso que espera banca. Só identificadores, sem dado de pessoa.</summary>
public sealed record EncaminharRecursoSemBanca(Guid ProcessoSeletivoId, Guid JulgamentoId);

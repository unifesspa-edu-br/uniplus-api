namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

/// <summary>Apresenta o recurso da pessoa candidata num prazo aberto. O reenvio do mesmo conteúdo devolve o recibo já emitido.</summary>
public sealed record ApresentarRecursoCommand(Guid ProcessoSeletivoId, Guid PrazoId, RecursoRequest Request) : ICommand<Result<RecursoRecebidoDto>>;

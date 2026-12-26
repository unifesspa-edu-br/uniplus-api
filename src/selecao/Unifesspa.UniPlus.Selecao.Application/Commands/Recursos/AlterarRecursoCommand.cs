namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
/// <summary>Altera o recurso apresentado, com uma versão nova, enquanto o prazo está aberto.</summary>
public sealed record AlterarRecursoCommand(Guid ProcessoSeletivoId, Guid PrazoId, RecursoRequest Request, PrecondicaoIfMatch Precondicao) : ICommand<Result<RecursoRecebidoDto>>;

namespace Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Cadastra como processo o rascunho na revisão informada.</summary>
public sealed record CadastrarProcessoDoRascunhoCommand(Guid Id, PrecondicaoIfMatch Precondicao) : ICommand<Result>;

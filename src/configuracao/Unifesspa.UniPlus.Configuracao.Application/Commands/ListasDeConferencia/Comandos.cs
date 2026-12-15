namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record CriarListaDeConferenciaCommand(string? Codigo, string? Nome, string? Descricao, IReadOnlyList<ItemDaListaDeclarado> Itens) : ICommand<Result<Guid>>;
public sealed record EdicaoDaListaDeConferenciaInput(string? Nome, string? Descricao, IReadOnlyList<ItemDaListaDeclarado> Itens);
public sealed record AtualizarListaDeConferenciaCommand(Guid Id, string? Nome, string? Descricao, IReadOnlyList<ItemDaListaDeclarado> Itens) : ICommand<Result>;
public sealed record AtivarListaDeConferenciaCommand(Guid Id) : ICommand<Result>;
public sealed record DesativarListaDeConferenciaCommand(Guid Id) : ICommand<Result>;

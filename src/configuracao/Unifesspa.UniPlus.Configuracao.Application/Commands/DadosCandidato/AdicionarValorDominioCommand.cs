namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Acrescenta valor a um dado de fonte global do administrador.</summary>
public sealed record AdicionarValorDominioCommand(Guid DadoId, string Codigo, string? Descricao, int? Ordem, string? Orientacao = null) : ICommand<Result>;

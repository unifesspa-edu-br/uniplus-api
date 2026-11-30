namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Corrige a descrição e a orientação de um valor de dado do administrador.</summary>
public sealed record CorrigirValorDominioCommand(Guid DadoId, string Codigo, string? Descricao, string? Orientacao) : ICommand<Result>;

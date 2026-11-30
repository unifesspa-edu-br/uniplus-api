namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Reordena todos os valores de um dado do administrador, pela lista completa de códigos.</summary>
public sealed record ReordenarValoresDominioCommand(Guid DadoId, IReadOnlyList<string>? Codigos) : ICommand<Result>;

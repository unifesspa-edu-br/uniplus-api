namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Altera os eixos do dado que o administrador cadastrou (ADR-0136): o código, a origem e o
/// vínculo não mudam. Os eixos chegam como token canônico UPPER_SNAKE.
/// </summary>
public sealed record AlterarDefinicaoDoDadoCandidatoCommand(Guid Id, DefinicaoDoDadoInput Definicao) : ICommand<Result>;

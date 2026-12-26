namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Pede o encerramento dos envios feitos pelas convocações cujo prazo já terminou e devolve quantos pediu.</summary>
public sealed record EncerrarPrazosDasConvocacoesCommand : ICommand<Result<int>>;

namespace Unifesspa.UniPlus.Selecao.Application.Commands.PreAnalise;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Avisa quem cuida das pré-análises que ainda impedem o novo envio perto do fim do prazo (UNI-REQ-0625).</summary>
public sealed record AvisarPreAnalisesSemConclusaoCommand : ICommand<Result<int>>;

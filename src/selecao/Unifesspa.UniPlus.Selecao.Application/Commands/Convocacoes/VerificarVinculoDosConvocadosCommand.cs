namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Pede a verificação do vínculo dos convocados de uma chamada.</summary>
public sealed record VerificarVinculoDosConvocadosCommand(Guid ProcessoSeletivoId, Guid FaseId, Guid ChamadaId)
    : ICommand<Result<VerificacaoDosConvocadosDto>>;

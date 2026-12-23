namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Verifica, para uma convocação do dono do token, se ele tem vínculo ativo de graduação na Unifesspa.</summary>
public sealed record VerificarVinculoNaConvocacaoCommand(Guid ProcessoSeletivoId, Guid ConvocacaoId)
    : ICommand<Result<ConsultaDeVinculoDto>>;

namespace Unifesspa.UniPlus.Selecao.Application.Commands.IndicacaoDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

/// <summary>Indica a banca de uma ou várias pessoas da chamada numa análise, todas ou nenhuma.</summary>
public sealed record IndicarBancaCommand(ChamadaNaIndicacao Chamada, Guid? AnaliseId, Guid? BancaId, IReadOnlyList<Guid>? ConvocacaoIds)
    : ICommand<Result<BancaIndicadaDto>>
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(IndicarBancaCommand);
}

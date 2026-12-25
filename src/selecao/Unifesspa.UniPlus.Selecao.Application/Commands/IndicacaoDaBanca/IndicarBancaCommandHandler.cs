namespace Unifesspa.UniPlus.Selecao.Application.Commands.IndicacaoDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class IndicarBancaCommandHandler
{
    public static async Task<Result<BancaIndicadaDto>> Handle(IndicarBancaCommand command, IProcessoSeletivoRepository processos,
        IndicacaoDaBancaPelaUnidade indicacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(indicacao);
        await processos.TravarParaLeituraAsync(command.Chamada.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return await indicacao.IndicarAsync(command, cancellationToken).ConfigureAwait(false);
    }
}

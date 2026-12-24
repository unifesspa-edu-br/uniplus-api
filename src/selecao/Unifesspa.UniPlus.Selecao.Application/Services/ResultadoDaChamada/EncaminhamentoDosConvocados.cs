namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

/// <summary>
/// Quantas pessoas da chamada concluíram o envio e ainda não foram a todas as bancas por que passam. Só devolve contagens: a causa de não se
/// saber a banca, ligada a uma pessoa, pode revelar a modalidade ou a deficiência dela.
/// </summary>
public sealed class EncaminhamentoDosConvocados(AnalisesDevidasDaConvocacao analises)
{
    /// <param name="chamada">A chamada.</param>
    /// <param name="semEnvio">Quem não concluiu o envio; nulo enquanto o envio está aberto.</param>
    /// <param name="cancellationToken">Cancelamento.</param>
    /// <returns>As contagens, ou nulo enquanto alguém ainda pode enviar.</returns>
    internal async Task<Result<AguardamEncaminhamentoDto?>> ContarAsync(
        ChamadaLocalizada chamada, IReadOnlySet<Guid>? semEnvio, CancellationToken cancellationToken)
    {
        // Sem a relação de quem não enviou, o envio ainda está aberto.
        if (semEnvio is null) return Result<AguardamEncaminhamentoDto?>.Success(null);

        Result<IReadOnlyDictionary<Guid, ApuracaoDoEncaminhamento>> apuradas = await analises
            .ApurarSituacoesAsync([.. chamada.Convocados.Where(convocado => !semEnvio.Contains(convocado.InscricaoId))],
                chamada.Item.LugaresDoResultado(), cancellationToken).ConfigureAwait(false);

        return apuradas.IsFailure
            ? Result<AguardamEncaminhamentoDto?>.Failure(apuradas.Error!)
            : Result<AguardamEncaminhamentoDto?>.Success(Contar([.. apuradas.Value!.Values]));
    }

    // A chamada convoca cada inscrição uma só vez: uma apuração por convocação é uma por pessoa.
    private static AguardamEncaminhamentoDto Contar(IReadOnlyList<ApuracaoDoEncaminhamento> apuradas) => new(
        apuradas.Count(static apurada => apurada.Situacao == SituacaoDoEncaminhamento.EsperandoBanca),
        apuradas.Count(static apurada => apurada.Situacao == SituacaoDoEncaminhamento.NaoDeterminada));
}

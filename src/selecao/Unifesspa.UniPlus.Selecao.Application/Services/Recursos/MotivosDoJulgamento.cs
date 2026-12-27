namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>Os motivos de um julgamento e se o resultado contestado é o de quem não enviou os documentos.</summary>
public sealed class MotivosDoJulgamento(IMotivoDeDecisaoDoProcessoRepository motivos, IOrigemDoResultadoContestado origem)
{
    internal async Task<Result<MotivosDaDecisao>> ListarAsync(
        JulgamentoDeRecurso julgamento, int numeroDaVersaoRegente, CancellationToken cancellationToken)
    {
        IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao = await motivos
            .ListarDaVersaoPublicadaAsync(julgamento.ProcessoSeletivoId, numeroDaVersaoRegente, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"A versão {numeroDaVersaoRegente}, que rege o julgamento {julgamento.Id}, não está publicada.");
        Result<bool> falta = await origem.ContestaFaltaDeEnvioAsync(julgamento, cancellationToken).ConfigureAwait(false);

        return falta.IsFailure
            ? Result<MotivosDaDecisao>.Failure(falta.Error!)
            : Result<MotivosDaDecisao>.Success(new(daVersao, falta.Value));
    }
}

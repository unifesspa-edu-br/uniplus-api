namespace Unifesspa.UniPlus.Selecao.Application.Services.ParecerDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

/// <summary>
/// Confere se o motivo do parecer está entre os que o edital, na versão informada, escolheu para o tipo de decisão e o lugar.
/// </summary>
internal sealed class ConferenciaDoMotivoDoParecer(IMotivoDeDecisaoDoProcessoRepository motivos)
{
    internal async Task<Result<MotivoDeDecisaoDoProcesso>> ConferirAsync(
        Guid motivoId, Guid processoId, int numeroDaVersao, TipoMotivoDeDecisao tipo, LugarDaDecisao lugar, CancellationToken ct)
    {
        IReadOnlyList<MotivoDeDecisaoDoProcesso>? escolhas = await motivos.ListarDaVersaoPublicadaAsync(processoId, numeroDaVersao, ct).ConfigureAwait(false);
        MotivoDeDecisaoDoProcesso? escolhido = escolhas?.FirstOrDefault(m => m.MotivoDeDecisaoOrigemId == motivoId && m.Tipo == tipo && m.Lugar == lugar);
        return escolhido is null
            ? Result<MotivoDeDecisaoDoProcesso>.Failure(new DomainError(ParecerDaInscricaoErrorCodes.MotivoNaoAceito,
                $"O motivo informado não pode ser usado nesta {(lugar.EtapaProcessoId is null ? "fase" : "etapa")}."))
            : Result<MotivoDeDecisaoDoProcesso>.Success(escolhido);
    }
}

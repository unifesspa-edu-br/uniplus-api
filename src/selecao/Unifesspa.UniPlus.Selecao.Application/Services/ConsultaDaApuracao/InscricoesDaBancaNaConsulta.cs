namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class InscricoesDaBancaNaConsulta(InscricoesDaApuracao inscricoes, AlcanceDaBancaNasInscricoes alcance)
{
    internal async Task<Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>>> ListarAsync(
        Guid processoId, FiltroDeModalidades filtro, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> lidas = await inscricoes.SelecionarAsync(processoId, null, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return lidas;
        Guid[] ids = [.. lidas.Value!.Select(static inscricao => inscricao.Id)];
        IReadOnlyDictionary<Guid, CodigosDeModalidadeDaInscricao> modalidades = await alcance.ModalidadesAsync(filtro, ids, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ResumoDaInscricaoDoProcesso> alcancadas = [.. lidas.Value!.Where(inscricao => AlcanceDaBancaNasInscricoes.Alcanca(filtro, modalidades, inscricao.Id))];
        return Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>>.Success(alcancadas);
    }
}

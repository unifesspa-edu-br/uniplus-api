namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

public sealed class ApuradorDaConsulta(InscricoesDaBancaNaConsulta inscricoes, IApuracaoDaHomologacao apuracao, IDecisoesDaHomologacaoRepository decisoes)
{
    internal async Task<Result<ConjuntoApurado>> ApurarAsync(OcorrenciaDaHomologacao ocorrencia, int numeroDaVersao,
        DateTimeOffset instante, FiltroDeModalidades? filtro, CancellationToken cancellationToken)
    {
        if (filtro is null) return Result<ConjuntoApurado>.Success(new([]));
        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> lidas = await inscricoes.ListarAsync(ocorrencia.ProcessoSeletivoId, filtro, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<ConjuntoApurado>.ValidationFailure(lidas.Errors);
        if (lidas.Value!.Count == 0) return Result<ConjuntoApurado>.Success(new([]));
        Guid[] ids = [.. lidas.Value!.Select(static inscricao => inscricao.Id)];
        Result<ApuracaoParcialDaHomologacao> resultado = await apuracao.ApurarComRecusasPorInscricaoAsync(
            ocorrencia, numeroDaVersao, ids, instante, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return Result<ConjuntoApurado>.ValidationFailure(resultado.Errors);
        return Result<ConjuntoApurado>.Success(await PareceresVigentesAsync(ocorrencia, ids, lidas.Value!, resultado.Value!, cancellationToken).ConfigureAwait(false));
    }

    private async Task<ConjuntoApurado> PareceresVigentesAsync(OcorrenciaDaHomologacao ocorrencia, Guid[] ids,
        IReadOnlyList<ResumoDaInscricaoDoProcesso> inscricoes, ApuracaoParcialDaHomologacao resultado, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, DecisaoVigenteDaInscricao> pareceres = await decisoes.ObterVigentesAsync(ocorrencia, ids, cancellationToken).ConfigureAwait(false);
        return Montar(inscricoes, resultado, pareceres);
    }

    private static ConjuntoApurado Montar(IReadOnlyList<ResumoDaInscricaoDoProcesso> inscricoes, ApuracaoParcialDaHomologacao resultado, IReadOnlyDictionary<Guid, DecisaoVigenteDaInscricao> pareceres)
    {
        Dictionary<Guid, string?> numeros = inscricoes.ToDictionary(static inscricao => inscricao.Id, static inscricao => inscricao.NumeroInscricao);
        return new(resultado.Propostas.Propostas.Select(proposta => LinhaApurada.De(numeros[proposta.InscricaoId], proposta, pareceres.GetValueOrDefault(proposta.InscricaoId)))
            .Concat(resultado.NaoApuradas.Select(recusa => LinhaApurada.De(numeros[recusa.InscricaoId], recusa, pareceres.GetValueOrDefault(recusa.InscricaoId)))));
    }
}

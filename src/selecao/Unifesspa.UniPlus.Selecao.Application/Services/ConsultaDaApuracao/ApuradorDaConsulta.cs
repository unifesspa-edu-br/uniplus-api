namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

public sealed class ApuradorDaConsulta(InscricoesDaBancaNaConsulta inscricoes, IApuracaoDaHomologacao apuracao)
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
        return resultado.IsFailure ? Result<ConjuntoApurado>.ValidationFailure(resultado.Errors)
            : Result<ConjuntoApurado>.Success(Montar(lidas.Value!, resultado.Value!));
    }

    private static ConjuntoApurado Montar(IReadOnlyList<ResumoDaInscricaoDoProcesso> inscricoes, ApuracaoParcialDaHomologacao resultado)
    {
        Dictionary<Guid, string?> numeros = inscricoes.ToDictionary(static inscricao => inscricao.Id, static inscricao => inscricao.NumeroInscricao);
        return new(resultado.Propostas.Propostas.Select(proposta => LinhaApurada.De(numeros[proposta.InscricaoId], proposta))
            .Concat(resultado.NaoApuradas.Select(recusa => LinhaApurada.De(numeros[recusa.InscricaoId], recusa))));
    }
}

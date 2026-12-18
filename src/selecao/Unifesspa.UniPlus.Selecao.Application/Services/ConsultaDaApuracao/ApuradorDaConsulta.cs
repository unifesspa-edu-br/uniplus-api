namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApuradorDaConsulta(InscricoesDaBancaNaConsulta inscricoes, IApuracaoDaHomologacao apuracao)
{
    internal async Task<Result<ConjuntoApurado>> ApurarAsync(OcorrenciaDaHomologacao ocorrencia, int numeroDaVersao,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> lidas = await inscricoes.ListarAsync(ocorrencia.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<ConjuntoApurado>.ValidationFailure(lidas.Errors);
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

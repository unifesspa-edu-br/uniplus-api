namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>A justificativa cifrada, ou a recusa dela, e o rascunho que nasce da conclusão; nulo sem conclusão em vigor.</summary>
internal sealed record DevolucaoDaPreAnalisePreparada(Result<DevolucaoPreparada> Justificativa, ReaberturaPreparada? Rascunho);

/// <summary>O que se cifra e se decifra antes dos bloqueios para devolver a pré-análise.</summary>
public sealed class PreparoDaDevolucaoDaPreAnalise(PreparoDaDevolucao justificativas,
    IAvaliacoesDaConvocacaoRepository avaliacoes, RascunhoDaPreAnaliseConcluida rascunhos)
{
    internal async Task<DevolucaoDaPreAnalisePreparada> PrepararAsync(
        AvaliacaoDaConvocacao preAnalise, string? justificativa, CancellationToken cancellationToken)
    {
        Result<DevolucaoPreparada> preparada = await justificativas.PrepararAsync(justificativa, cancellationToken).ConfigureAwait(false);
        ConclusaoDaPreAnalise? ultima = preAnalise.SituacaoDaPreAnalise == SituacaoDaPreAnalise.Concluida
            ? await avaliacoes.ObterUltimaConclusaoAsync(preAnalise.Id, cancellationToken).ConfigureAwait(false)
            : null;
        return new(preparada, ultima is null
            ? null
            : await rascunhos.PrepararAsync(ultima, cancellationToken).ConfigureAwait(false));
    }
}

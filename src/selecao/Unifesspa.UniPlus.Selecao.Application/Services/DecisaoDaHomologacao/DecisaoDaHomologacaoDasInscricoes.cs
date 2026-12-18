namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

internal sealed class DecisaoDaHomologacaoDasInscricoes(ConferenciaDasCondicoesDoAto conferenciaCondicoes,
    ConferenciaDasInscricoesDaDecisao inscricoes, GravacaoDasDecisoes gravacao) : IDecisaoDaHomologacaoDasInscricoes
{
    public async Task<Result<ReciboDasDecisoesDto>> DecidirAsync(PedidoDaDecisao pedido, AtoAutorizadoDaBanca ato,
        Guid processoId, DateTimeOffset instante, CancellationToken ct)
    {
        IReadOnlyList<FieldError> declaracao = pedido.RecusasDaDeclaracao();
        if (pedido.InscricaoIds.Count > PedidoDaDecisao.LimiteDeInscricoes)
            return Result<ReciboDasDecisoesDto>.ValidationFailure(declaracao);
        CondicoesDoAto condicoes = await conferenciaCondicoes
            .ConferirAsync(pedido, ato, processoId, instante, ct).ConfigureAwait(false);
        InscricoesAptas aptas = await inscricoes
            .ConferirAsync(pedido, condicoes, instante, ct).ConfigureAwait(false);
        FieldError[] recusas = [.. declaracao, .. condicoes.Recusas, .. aptas.Recusas];
        return recusas.Length > 0 ? Result<ReciboDasDecisoesDto>.ValidationFailure(recusas)
            : await gravacao.GravarAsync(pedido, condicoes, aptas, ato, instante, ct).ConfigureAwait(false);
    }
}

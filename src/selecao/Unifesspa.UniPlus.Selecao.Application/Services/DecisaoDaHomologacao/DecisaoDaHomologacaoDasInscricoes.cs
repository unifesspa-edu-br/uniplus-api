namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

public sealed class DecisaoDaHomologacaoDasInscricoes
{
    private readonly ConferenciaDasCondicoesDoAto _condicoes;
    private readonly ConferenciaDasInscricoesDaDecisao _inscricoes;
    private readonly GravacaoDasDecisoes _gravacao;

    internal DecisaoDaHomologacaoDasInscricoes(ConferenciaDasCondicoesDoAto condicoes, ConferenciaDasInscricoesDaDecisao inscricoes, GravacaoDasDecisoes gravacao)
    {
        _condicoes = condicoes;
        _inscricoes = inscricoes;
        _gravacao = gravacao;
    }
    internal async Task<Result<ReciboDasDecisoesDto>> DecidirAsync(PedidoDaDecisao pedido, AtoAutorizadoDaBanca ato,
        Guid processoId, DateTimeOffset instante, CancellationToken ct)
    {
        IReadOnlyList<FieldError> declaracao = pedido.RecusasDaDeclaracao();
        if (pedido.InscricaoIds.Count > PedidoDaDecisao.LimiteDeInscricoes)
            return Result<ReciboDasDecisoesDto>.ValidationFailure(declaracao);
        CondicoesDoAto condicoes = await _condicoes
            .ConferirAsync(pedido, ato, processoId, instante, ct).ConfigureAwait(false);
        InscricoesAptas aptas = await _inscricoes
            .ConferirAsync(pedido, condicoes, instante, ct).ConfigureAwait(false);
        FieldError[] recusas = [.. declaracao, .. condicoes.Recusas, .. aptas.Recusas];
        return recusas.Length > 0 ? Result<ReciboDasDecisoesDto>.ValidationFailure(recusas)
            : await _gravacao.GravarAsync(pedido, condicoes, aptas, ato, instante, ct).ConfigureAwait(false);
    }
}

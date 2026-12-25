namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Encaminha as pessoas à banca que a unidade indicou, todas ou nenhuma. Trava todas as bancas da análise, na mesma ordem do
/// encaminhamento automático, e só então lê o modo, quem já tem banca e se a indicada está completa.
/// </summary>
public sealed class IndicacaoDaBancaPelaUnidade(LeituraDasAnalisesDaChamada analises, AnalisesQueCabemAUnidade cabem,
    ConferenciaDaIndicacao conferencia, IComposicaoDaBancaRepository composicoes, EncaminhamentoDaConvocacaoAsBancas encaminhamento,
    AutoriaDoAto autoria, IUnitOfWork unidade)
{
    /// <remarks>Quem chama já abriu a transação e travou o processo para leitura.</remarks>
    internal async Task<Result<BancaIndicadaDto>> IndicarAsync(IndicarBancaCommand command, CancellationToken cancellationToken)
    {
        PedidoDeIndicacao pedido = PedidoDeIndicacao.De(command);
        if (pedido.Recusas.Count > 0) return Result<BancaIndicadaDto>.ValidationFailure(pedido.Recusas);
        Result<AnalisesDaChamada> lidas = await analises
            .LerAsync(command.Chamada.Fase, command.Chamada.Chamada.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<BancaIndicadaDto>.ValidationFailure(lidas.Errors);
        return lidas.Value!.Com(pedido.AnaliseId) is { } analise
            ? await SobTravaAsync(new(command.Chamada, lidas.Value.NumeroDaVersao, analise, pedido), cancellationToken).ConfigureAwait(false)
            : Result<BancaIndicadaDto>.ValidationFailure([new("analiseId", IndicacaoDaBancaErrors.AnaliseInexistente())]);
    }

    private async Task<Result<BancaIndicadaDto>> SobTravaAsync(IndicacaoAConferir indicacao, CancellationToken cancellationToken)
    {
        await composicoes.TravarParaEncaminharAsync(indicacao.Chamada.ProcessoSeletivoId,
            [.. indicacao.Analise.Analise.Bancas.Select(static banca => banca.Id)], cancellationToken).ConfigureAwait(false);
        if (await RecusaDoModoAsync(indicacao, cancellationToken).ConfigureAwait(false) is { } doModo)
            return Result<BancaIndicadaDto>.Failure(doModo);

        DateTimeOffset instante = autoria.Agora();
        IndicacaoConferida conferida = await conferencia.ConferirAsync(indicacao, instante, cancellationToken).ConfigureAwait(false);
        return conferida.Recusas.Count > 0
            ? Result<BancaIndicadaDto>.ValidationFailure(conferida.Recusas)
            : await GravarAsync(indicacao, conferida.Convocados, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<DomainError?> RecusaDoModoAsync(IndicacaoAConferir indicacao, CancellationToken cancellationToken)
    {
        IReadOnlyList<AnaliseNoLugar> daUnidade = await cabem
            .DentreAsync(indicacao.Chamada.ProcessoSeletivoId, [indicacao.Analise], cancellationToken).ConfigureAwait(false);
        return daUnidade.Count > 0 ? null : IndicacaoDaBancaErrors.AnaliseAutomatica();
    }

    private async Task<Result<BancaIndicadaDto>> GravarAsync(IndicacaoAConferir indicacao, IReadOnlyList<ConvocacaoView> convocados,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        string conta = autoria.Autora().ContaId;
        foreach (ConvocacaoView convocacao in convocados)
        {
            encaminhamento.Adicionar(convocacao, indicacao.Analise.ComoDevida(), indicacao.Pedido.BancaId, instante, conta);
        }

        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<BancaIndicadaDto>.Success(new(convocados.Count, instante));
    }
}

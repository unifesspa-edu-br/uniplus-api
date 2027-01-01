namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Quantas análises de uma convocação tiveram cada desfecho; só quantidades. A que espera a
/// indicação da unidade não é contada.
/// </summary>
internal sealed record ResultadoDoEncaminhamento(int Encaminhadas, int SemBancaPronta, int SemBancaPrevista, int EtapasIndeterminadas);

/// <summary>
/// Manda uma convocação a uma banca de cada análise a que ela já pode ir. Trava juntas todas as bancas possíveis, na mesma ordem para
/// todos, e só então lê quem já recebeu e quem está pronto: dois convocados ao mesmo tempo contam um ao outro, e o mesmo
/// convocado vai uma só vez. A análise sem banca pronta, ou cuja banca a unidade indica, espera sem impedir as demais.
/// </summary>
public sealed class EncaminhamentoDaConvocacaoAsBancas(AnalisesDevidasDaConvocacao analises, EscolhaDoDestinoDaConvocacao destinos,
    GravacaoDoEncaminhamento gravacao, IComposicaoDaBancaRepository composicoes, IEncaminhamentosDaConvocacaoRepository encaminhamentos,
    TimeProvider relogio)
{
    /// <remarks>Quem chama já abriu a transação, travou o processo para leitura e confirma o que foi incluído.</remarks>
    internal async Task<ResultadoDoEncaminhamento> EncaminharAsync(ConvocacaoView convocacao, CancellationToken cancellationToken)
    {
        AnalisesDevidas apuradas = await analises.ApurarAsync(convocacao, cancellationToken).ConfigureAwait(false);
        (int encaminhadas, int esperam) = apuradas.Devidas.Count == 0 ? (0, 0)
            : await EncaminharSobTravaAsync(convocacao, apuradas.Devidas, cancellationToken).ConfigureAwait(false);
        return new(encaminhadas, esperam, apuradas.SemBancaPrevista, apuradas.EtapasIndeterminadas);
    }

    /// <summary>
    /// Se a convocação já tem banca pronta para alguma análise que o sistema distribui e que ainda espera. Não trava: serve só para
    /// decidir pedir o encaminhamento, que confere tudo de novo.
    /// </summary>
    internal async Task<bool> TemParaOndeIrAsync(ConvocacaoView convocacao, CancellationToken cancellationToken)
    {
        AnalisesDevidas apuradas = await analises.ApurarAsync(convocacao, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow();
        foreach (AnaliseDevida analise in await destinos.NoAutomaticoAsync(convocacao.ProcessoSeletivoId, apuradas.Devidas, cancellationToken).ConfigureAwait(false))
        {
            if (await destinos.HaDestinoAsync(convocacao.ProcessoSeletivoId, analise, instante, cancellationToken).ConfigureAwait(false)) return true;
        }
        return false;
    }

    private async Task<(int Encaminhadas, int Esperam)> EncaminharSobTravaAsync(
        ConvocacaoView convocacao, IReadOnlyList<AnaliseDevida> devidas, CancellationToken cancellationToken)
    {
        AnaliseDevida[] pendentes = await TravarELerPendentesAsync(convocacao, devidas, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow();
        int encaminhadas = 0;
        foreach (AnaliseDevida analise in pendentes)
        {
            if (await destinos.EscolherAsync(convocacao, analise, instante, cancellationToken).ConfigureAwait(false) is not { } banca) continue;
            gravacao.Adicionar(convocacao, analise, banca, instante);
            encaminhadas++;
        }
        return (encaminhadas, pendentes.Length - encaminhadas);
    }

    /// <summary>
    /// Trava as bancas e, só depois, lê o que já foi feito e o modo de cada análise: definir o modo trava a primeira banca dela, e o
    /// encaminhamento que esperou por essa trava segue o modo novo.
    /// </summary>
    private async Task<AnaliseDevida[]> TravarELerPendentesAsync(
        ConvocacaoView convocacao, IReadOnlyList<AnaliseDevida> devidas, CancellationToken cancellationToken)
    {
        await composicoes.TravarParaEncaminharAsync(convocacao.ProcessoSeletivoId,
            [.. devidas.SelectMany(static analise => analise.Bancas).Select(static banca => banca.Id)], cancellationToken).ConfigureAwait(false);
        IReadOnlySet<Guid> jaFeitas = await encaminhamentos.ListarAnalisesJaEncaminhadasAsync(convocacao.Id, cancellationToken).ConfigureAwait(false);
        return await destinos.NoAutomaticoAsync(convocacao.ProcessoSeletivoId,
            [.. devidas.Where(analise => !jaFeitas.Contains(analise.PrimeiraBancaId))], cancellationToken).ConfigureAwait(false);
    }
}

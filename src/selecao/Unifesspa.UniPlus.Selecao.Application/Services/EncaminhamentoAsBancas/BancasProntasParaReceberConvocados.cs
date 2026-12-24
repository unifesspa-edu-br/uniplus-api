namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>Diz quais bancas de uma análise podem receber convocados num instante, pela composição que o edital exige de cada uma.</summary>
public sealed class BancasProntasParaReceberConvocados(IComposicaoDaBancaRepository composicoes)
{
    /// <summary>A banca que o processo não tem mais fica sem composição e não está pronta.</summary>
    /// <remarks>Quem vai gravar chama depois de travar as bancas: a composição lida antes da trava pode ter mudado.</remarks>
    internal async Task<IReadOnlySet<Guid>> DentreAsync(Guid processoId, Guid faseId, Guid? etapaId, IReadOnlyList<BancaDaAnalise> bancas,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, ComposicaoDaBanca> lidas = await composicoes.ListarParaLeituraAsync(
            processoId, faseId, etapaId, [.. bancas.Select(static banca => banca.Id)], cancellationToken).ConfigureAwait(false);

        return bancas.Where(banca => lidas.TryGetValue(banca.Id, out ComposicaoDaBanca? composicao)
            && composicao.ProntaParaReceberConvocados(banca.Composicao, instante)).Select(static banca => banca.Id).ToHashSet();
    }
}

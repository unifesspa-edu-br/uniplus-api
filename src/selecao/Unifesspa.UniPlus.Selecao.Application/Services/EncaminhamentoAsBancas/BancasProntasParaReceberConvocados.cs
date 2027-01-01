namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <param name="Prontas">As que podem receber convocados.</param>
/// <param name="Encerradas">As que a unidade encerrou, que não recebem ninguém, tenham ou não a composição completa.</param>
internal sealed record CondicaoDasBancas(
    IReadOnlySet<Guid> Prontas, IReadOnlySet<Guid> Encerradas, IReadOnlyDictionary<Guid, ComposicaoDaBanca> Composicoes);

/// <summary>
/// Diz quais bancas de uma análise podem receber convocados num instante: as que a unidade não encerrou e têm a composição que o edital
/// exige. Lê todas juntas: a quantidade de consultas não depende de quantas bancas a análise tem.
/// </summary>
public sealed class BancasProntasParaReceberConvocados(IComposicaoDaBancaRepository composicoes, ICadastroDaBancaRepository cadastros)
{
    /// <remarks>Quem vai gravar chama depois de travar as bancas, como em <see cref="LerAsync"/>.</remarks>
    internal async Task<IReadOnlySet<Guid>> DentreAsync(Guid processoId, Guid faseId, Guid? etapaId, IReadOnlyList<BancaDaAnalise> bancas,
        DateTimeOffset instante, CancellationToken cancellationToken) =>
        (await LerAsync(processoId, faseId, etapaId, bancas, instante, cancellationToken).ConfigureAwait(false)).Prontas;

    /// <summary>A banca que o processo não tem mais fica sem composição e não está pronta.</summary>
    /// <remarks>
    /// Quem vai gravar chama depois de travar as bancas: a composição e o encerramento lidos antes da trava podem ter mudado.
    /// </remarks>
    internal async Task<CondicaoDasBancas> LerAsync(Guid processoId, Guid faseId, Guid? etapaId, IReadOnlyList<BancaDaAnalise> bancas,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. bancas.Select(static banca => banca.Id)];
        IReadOnlySet<Guid> encerradas = await cadastros.ListarEncerradasAsync(processoId, ids, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ComposicaoDaBanca> lidas = await composicoes
            .ListarParaLeituraAsync(processoId, faseId, etapaId, ids, cancellationToken).ConfigureAwait(false);

        HashSet<Guid> prontas = bancas.Where(banca => !encerradas.Contains(banca.Id)
            && lidas.TryGetValue(banca.Id, out ComposicaoDaBanca? composicao)
            && composicao.ProntaParaReceberConvocados(banca.Composicao, instante)).Select(static banca => banca.Id).ToHashSet();
        return new(prontas, encerradas, lidas);
    }
}

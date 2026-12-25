namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Separa as análises em que é a unidade que escolhe a banca de cada pessoa: as que estão em modo manual, inclusive as sem definição,
/// qualquer que seja o número de bancas delas.
/// </summary>
public sealed class AnalisesQueCabemAUnidade(IFormaDeEncaminhamentoRepository formas)
{
    /// <remarks>Quem vai gravar já travou as bancas das análises: o modo não muda até o fim da transação.</remarks>
    internal async Task<IReadOnlyList<AnaliseNoLugar>> DentreAsync(
        Guid processoId, IReadOnlyList<AnaliseNoLugar> analises, CancellationToken cancellationToken)
    {
        if (analises.Count == 0) return [];
        IReadOnlyDictionary<Guid, FormaEmVigor> emVigor = await formas.ObterEmVigorAsync(
            processoId, [.. analises.Select(static analise => analise.Id)], cancellationToken).ConfigureAwait(false);
        return [.. analises.Where(analise => emVigor[analise.Id].Forma == FormaDeEncaminhamento.Manual)];
    }
}

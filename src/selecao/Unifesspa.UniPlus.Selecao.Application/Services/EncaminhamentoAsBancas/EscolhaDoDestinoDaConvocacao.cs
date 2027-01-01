namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EscolhaDoDestinoDaConvocacao(BancasProntasParaReceberConvocados prontas, IFormaDeEncaminhamentoRepository formas,
    IEncaminhamentosDaConvocacaoRepository encaminhamentos)
{
    internal async Task<AnaliseDevida[]> NoAutomaticoAsync(
        Guid processoId, IReadOnlyList<AnaliseDevida> devidas, CancellationToken cancellationToken)
    {
        if (devidas.Count == 0) return [];
        IReadOnlyDictionary<Guid, FormaEmVigor> emVigor = await formas
            .ObterEmVigorAsync(processoId, [.. devidas.Select(static analise => analise.PrimeiraBancaId)], cancellationToken).ConfigureAwait(false);
        return [.. devidas.Where(analise => emVigor[analise.PrimeiraBancaId].Forma == FormaDeEncaminhamento.Automatica)];
    }

    internal async Task<bool> HaDestinoAsync(
        Guid processoId, AnaliseDevida analise, DateTimeOffset instante, CancellationToken cancellationToken) =>
        (await prontas.DentreAsync(processoId, analise.FaseId, analise.EtapaId, analise.Bancas, instante, cancellationToken).ConfigureAwait(false)).Count > 0;

    /// <remarks>Quem chama já travou as bancas da análise.</remarks>
    internal async Task<Guid?> EscolherAsync(
        ConvocacaoView convocacao, AnaliseDevida analise, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Guid[] naOrdem = [.. analise.Bancas.Select(static banca => banca.Id)];
        IReadOnlySet<Guid> emCondicoes = await prontas.DentreAsync(
            convocacao.ProcessoSeletivoId, analise.FaseId, analise.EtapaId, analise.Bancas, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, int> recebidas = await encaminhamentos
            .ContarPessoasPorBancaAsync(convocacao.ChamadaId, naOrdem, cancellationToken).ConfigureAwait(false);
        return EscolhaDaBanca.Escolher(naOrdem, emCondicoes, recebidas);
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;

/// <summary>
/// Apura onde está, numa análise, cada pessoa convocada nas chamadas: a que já tem banca e, das demais, a que passa pela análise ou de
/// quem ainda não se sabe se passa. Quem a análise não atende pela modalidade, ou que a condição do público deixa de fora, não entra.
/// Não confere acesso: quem chama já autorizou.
/// </summary>
public sealed class ApuracaoDasConvocacoesDaAnalise(LeituraDosConvocadosNaIndicacao convocados, AnalisesQueCabemAUnidade cabem)
{
    /// <param name="chamadas">A análise em cada chamada que a tem.</param>
    /// <param name="filtro">O que restringe as pessoas.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Só as pessoas que o filtro aceita, na ordem das convocações.</returns>
    internal async Task<IReadOnlyList<ConvocacaoNaAnalise>> ApurarAsync(
        IReadOnlyList<AnaliseNaChamada> chamadas, FiltroDasConvocacoesDaAnalise filtro, CancellationToken cancellationToken)
    {
        ConvocadoDaChamada[] atendidos = await AtendidosAsync(chamadas, filtro, cancellationToken).ConfigureAwait(false);
        if (atendidos.Length == 0) return [];
        SituacaoDosConvocados situacao = await convocados
            .SituacaoAsync([.. atendidos.Select(static convocado => convocado.Convocacao)], cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, Ternario> passagens = await PassagensAsync([.. atendidos.Where(convocado =>
            situacao.Banca(convocado.Convocacao.Id, convocado.DaChamada.Analise) is null)], cancellationToken).ConfigureAwait(false);
        bool daUnidade = await DaUnidadeAsync(atendidos[0], cancellationToken).ConfigureAwait(false);
        return [.. atendidos.Select(convocado => Apurar(convocado, situacao, passagens, daUnidade))
            .OfType<ConvocacaoNaAnalise>().Where(filtro.Aceita).OrderBy(static linha => linha.IdDaLinha)];
    }

    private async Task<ConvocadoDaChamada[]> AtendidosAsync(
        IReadOnlyList<AnaliseNaChamada> chamadas, FiltroDasConvocacoesDaAnalise filtro, CancellationToken cancellationToken)
    {
        Dictionary<Guid, AnaliseNaChamada> porChamada = chamadas.Where(daFase => filtro.Aceita(daFase.Chamada))
            .ToDictionary(static daFase => daFase.Chamada.ChamadaId);
        if (porChamada.Count == 0) return [];
        return [.. (await convocados.DasChamadasAsync(porChamada.Keys, cancellationToken).ConfigureAwait(false))
            .Select(convocacao => new ConvocadoDaChamada(convocacao, porChamada[convocacao.ChamadaId]))
            .Where(static convocado => convocado.DaChamada.Analise.Atende(convocado.Modalidade))
            .Where(filtro.Aceita)];
    }

    // A passagem se apura junta para quem segue a mesma versão do edital.
    private async Task<Dictionary<Guid, Ternario>> PassagensAsync(
        IReadOnlyList<ConvocadoDaChamada> semBanca, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Ternario> passagens = [];
        foreach (IGrouping<int, ConvocadoDaChamada> daVersao in semBanca.GroupBy(static convocado => convocado.DaChamada.NumeroDaVersao))
        {
            IReadOnlyDictionary<Guid, Ternario> lidas = await convocados.PassamAsync([.. daVersao.Select(static item => item.Convocacao)],
                daVersao.First().DaChamada.Analise.Lugar, daVersao.Key, cancellationToken).ConfigureAwait(false);
            foreach ((Guid convocacaoId, Ternario passa) in lidas) passagens[convocacaoId] = passa;
        }

        return passagens;
    }

    // O modo é da análise, que tem a mesma identificação em todas as versões.
    private async Task<bool> DaUnidadeAsync(ConvocadoDaChamada convocado, CancellationToken cancellationToken) =>
        (await cabem.DentreAsync(convocado.Convocacao.ProcessoSeletivoId, [convocado.DaChamada.Analise], cancellationToken)
            .ConfigureAwait(false)).Count > 0;

    private static ConvocacaoNaAnalise? Apurar(ConvocadoDaChamada convocado, SituacaoDosConvocados situacao,
        Dictionary<Guid, Ternario> passagens, bool daUnidade)
    {
        Guid id = convocado.Convocacao.Id;
        if (situacao.Banca(id, convocado.DaChamada.Analise) is { } banca) return new(convocado, SituacaoNaAnalise.ComBanca, banca);
        SituacaoNaAnalise? semBanca = passagens[id] switch
        {
            Ternario.Falso => null,
            Ternario.Indeterminado => SituacaoNaAnalise.DadoAusenteNaInscricao,
            _ when !situacao.EnvioConcluido(id, convocado.DaChamada.Analise.Lugar) => SituacaoNaAnalise.EnvioNaoConcluido,
            _ => daUnidade ? SituacaoNaAnalise.EsperaIndicacao : SituacaoNaAnalise.EsperaDistribuicao,
        };
        return semBanca is { } apurada ? new(convocado, apurada, BancaId: null) : null;
    }
}

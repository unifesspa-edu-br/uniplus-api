namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Quantos encaminhamentos foram feitos e quantas análises aguardam; só quantidades. A que espera a
/// indicação da unidade não é contada.
/// </summary>
internal sealed record ResultadoDoEncaminhamento(int Encaminhadas, int SemBancaPronta, int SemBancaPrevista, int EtapasIndeterminadas)
{
    internal IReadOnlyList<object> Mensagens { get; init; } = Array.Empty<object>();
}

/// <summary>
/// Manda uma convocação a uma banca de cada análise a que ela já pode ir. Trava juntas todas as bancas possíveis, na mesma ordem para
/// todos, e só então lê quem já recebeu e quem está pronto: dois convocados ao mesmo tempo contam um ao outro, e o mesmo
/// convocado vai uma só vez. A análise sem banca pronta, ou cuja banca a unidade indica, espera sem impedir as demais.
/// </summary>
public sealed class EncaminhamentoDaConvocacaoAsBancas(AnalisesDevidasDaConvocacao analises, EscolhaDoDestinoDaConvocacao destinos,
    GravacaoDoEncaminhamento gravacao, IComposicaoDaBancaRepository composicoes, IEncaminhamentosDaConvocacaoRepository encaminhamentos,
    TimeProvider relogio, MarcacaoDasEntrevistasDaAnalise marcacao)
{
    /// <remarks>Quem chama já abriu a transação, travou o processo para leitura e confirma o que foi incluído.</remarks>
    internal async Task<ResultadoDoEncaminhamento> EncaminharAsync(ConvocacaoView convocacao, CancellationToken cancellationToken)
    {
        AnalisesDevidas apuradas = await analises.ApurarAsync(convocacao, cancellationToken).ConfigureAwait(false);
        (int encaminhadas, int esperam, IReadOnlyList<object> mensagens) = apuradas.Devidas.Count == 0 ? (0, 0, Array.Empty<object>())
            : await EncaminharSobTravaAsync(convocacao, apuradas.Devidas, cancellationToken).ConfigureAwait(false);
        return new(encaminhadas, esperam, apuradas.SemBancaPrevista, apuradas.EtapasIndeterminadas) { Mensagens = mensagens };
    }

    /// <summary>
    /// Se a convocação já tem banca pronta para alguma análise que o sistema distribui e que ainda espera. Não trava: serve só para
    /// decidir pedir o encaminhamento, que confere tudo de novo.
    /// </summary>
    internal async Task<bool> TemParaOndeIrAsync(ConvocacaoView convocacao, HashSet<(Guid, Guid)> entrevistas, CancellationToken cancellationToken)
    {
        AnalisesDevidas apuradas = await analises.ApurarAsync(convocacao, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow();
        AnaliseDevida[] automaticas = await destinos.NoAutomaticoAsync(convocacao.ProcessoSeletivoId, apuradas.Devidas, cancellationToken).ConfigureAwait(false);
        bool pedir = await HaDestinoComumAsync(convocacao.ProcessoSeletivoId, automaticas, instante, cancellationToken).ConfigureAwait(false);
        (Guid, Guid)[] encontradas = [.. automaticas.Where(EhEntrevista).Select(a => (convocacao.ChamadaId, a.PrimeiraBancaId))];
        pedir |= encontradas.Any(chave => !entrevistas.Contains(chave));
        entrevistas.UnionWith(encontradas);
        return pedir;
    }

    private async Task<bool> HaDestinoComumAsync(Guid processoId, IReadOnlyList<AnaliseDevida> automaticas,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        foreach (AnaliseDevida analise in automaticas.Where(static a => !EhEntrevista(a)))
        {
            if (await destinos.HaDestinoAsync(processoId, analise, instante, cancellationToken).ConfigureAwait(false)) return true;
        }
        return false;
    }

    private async Task<(int Encaminhadas, int Esperam, IReadOnlyList<object> Mensagens)> EncaminharSobTravaAsync(
        ConvocacaoView convocacao, IReadOnlyList<AnaliseDevida> devidas, CancellationToken cancellationToken)
    {
        AnaliseDevida[] pendentes = await TravarELerPendentesAsync(convocacao, devidas, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow();
        int encaminhadas = 0;
        int esperam = 0;
        List<object> mensagens = [];
        foreach (AnaliseDevida analise in pendentes)
        {
            (int feitas, int espera, IReadOnlyList<object> emitidas) = await EncaminharAnaliseAsync(
                convocacao, analise, instante, cancellationToken).ConfigureAwait(false);
            encaminhadas += feitas;
            esperam += espera;
            mensagens.AddRange(emitidas);
        }
        return (encaminhadas, esperam, mensagens.Count == 0 ? Array.Empty<object>() : mensagens);
    }

    private async Task<(int, int, IReadOnlyList<object>)> EncaminharAnaliseAsync(
        ConvocacaoView convocacao, AnaliseDevida analise, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (EhEntrevista(analise))
        {
            ResultadoDaMarcacaoDasEntrevistas resultado = await marcacao.AgendarEsperaDaAnaliseAsync(
                convocacao.ProcessoSeletivoId, convocacao.ChamadaId, analise, instante, cancellationToken).ConfigureAwait(false);
            return (resultado.Quantidade, resultado.Quantidade == 0 ? 1 : 0, resultado.Mensagens);
        }
        if (await destinos.EscolherAsync(convocacao, analise, instante, cancellationToken).ConfigureAwait(false) is not { } banca) return (0, 1, []);
        gravacao.Adicionar(convocacao, analise, banca, instante);
        return (1, 0, []);
    }

    internal static bool EhEntrevista(AnaliseDevida analise) => analise.Bancas.Count > 0 && analise.Bancas.All(EhPorVideo);

    internal static bool EhPorVideo(BancaDaAnalise banca) =>
        banca.Sessao is { } sessao && CatalogoDe<FormaDaSessao>.Obter(sessao.Forma) == FormaDaSessao.Videoconferencia;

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

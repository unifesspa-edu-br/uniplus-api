namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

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
public sealed class EncaminhamentoDaConvocacaoAsBancas(AnalisesDevidasDaConvocacao analises, IComposicaoDaBancaRepository composicoes,
    IFormaDeEncaminhamentoRepository formas, IEncaminhamentosDaConvocacaoRepository encaminhamentos, TimeProvider relogio)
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
        foreach (AnaliseDevida analise in await NoAutomaticoAsync(convocacao.ProcessoSeletivoId, apuradas.Devidas, cancellationToken).ConfigureAwait(false))
        {
            if ((await ProntasAsync(convocacao.ProcessoSeletivoId, analise, instante, cancellationToken).ConfigureAwait(false)).Count > 0) return true;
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
            if (await EscolherAsync(convocacao, analise, instante, cancellationToken).ConfigureAwait(false) is not { } banca) continue;
            Adicionar(convocacao, analise, banca, instante);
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
        return await NoAutomaticoAsync(convocacao.ProcessoSeletivoId,
            [.. devidas.Where(analise => !jaFeitas.Contains(analise.PrimeiraBancaId))], cancellationToken).ConfigureAwait(false);
    }

    /// <summary>As análises que o sistema distribui; nas demais, a unidade indica a banca, mesmo quando há uma só.</summary>
    private async Task<AnaliseDevida[]> NoAutomaticoAsync(Guid processoId, IReadOnlyList<AnaliseDevida> devidas, CancellationToken cancellationToken)
    {
        if (devidas.Count == 0) return [];
        IReadOnlyDictionary<Guid, FormaEmVigor> emVigor = await formas
            .ObterEmVigorAsync(processoId, [.. devidas.Select(static analise => analise.PrimeiraBancaId)], cancellationToken).ConfigureAwait(false);
        return [.. devidas.Where(analise => emVigor[analise.PrimeiraBancaId].Forma == FormaDeEncaminhamento.Automatica)];
    }

    private async Task<Guid?> EscolherAsync(
        ConvocacaoView convocacao, AnaliseDevida analise, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Guid[] naOrdem = [.. analise.Bancas.Select(static banca => banca.Id)];
        HashSet<Guid> prontas = await ProntasAsync(convocacao.ProcessoSeletivoId, analise, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, int> recebidas = await encaminhamentos
            .ContarPessoasPorBancaAsync(convocacao.ChamadaId, naOrdem, cancellationToken).ConfigureAwait(false);
        return EscolhaDaBanca.Escolher(naOrdem, prontas, recebidas);
    }

    /// <summary>A banca que o processo não tem mais fica sem composição e não está pronta.</summary>
    private async Task<HashSet<Guid>> ProntasAsync(Guid processoId, AnaliseDevida analise, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        HashSet<Guid> prontas = [];
        foreach (BancaDaAnalise banca in analise.Bancas)
        {
            ComposicaoDaBanca? composicao = await composicoes
                .ObterParaLeituraAsync(processoId, analise.FaseId, analise.EtapaId, banca.Id, cancellationToken).ConfigureAwait(false);
            if (composicao?.ProntaParaReceberConvocados(banca.Composicao, instante) == true) prontas.Add(banca.Id);
        }
        return prontas;
    }

    /// <param name="indicadaPor">A conta de quem indicou a banca; nula quando o sistema a escolheu.</param>
    internal void Adicionar(ConvocacaoView convocacao, AnaliseDevida analise, Guid banca, DateTimeOffset instante, string? indicadaPor = null)
    {
        ChamadaDosConvocados chamada = new(convocacao.ChamadaId, NumeroDaChamada.Criar(convocacao.NumeroDaChamada).Value!,
            convocacao.ProcessoSeletivoId, convocacao.VersaoConfiguracaoId);
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(chamada,
            new(convocacao.Id, convocacao.InscricaoId, convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo), banca, analise.PrimeiraBancaId, instante, indicadaPor);
        encaminhamentos.Adicionar(encaminhamento, AvaliacaoDaConvocacao.Do(encaminhamento));
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reúne as bancas e decide os recursos contra decisões de chamada.</summary>
public sealed class DistribuicaoDoRecursoDeChamada(
    BancasDoRecursoDaChamada bancas, IFormaDeEncaminhamentoRepository formas, AptidaoDasBancasDoRecurso aptidao)
{
    internal async Task<Dictionary<JulgamentoDeRecurso, BancasDoRecurso?>> ReunirAsync(
        IReadOnlyList<JulgamentoDeRecurso> julgamentos, CancellationToken cancellationToken)
    {
        JulgamentoDeRecurso[] pendentes = [.. julgamentos.Where(static j => j.ChamadaId is not null && j.EncaminhamentoAtual is null)];
        await bancas.CarregarConvocacoesAsync(pendentes, cancellationToken).ConfigureAwait(false);
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas = [];
        foreach (JulgamentoDeRecurso julgamento in pendentes)
        {
            reunidas[julgamento] = await bancas.LerAsync(julgamento, cancellationToken).ConfigureAwait(false);
        }
        return reunidas;
    }

    internal async Task<Dictionary<JulgamentoDeRecurso, DecisaoDoEncaminhamentoDaChamada>> DecidirAsync(
        Guid processo, IReadOnlyDictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas, CancellationToken cancellationToken)
    {
        (Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> relidas, IReadOnlyDictionary<Guid, FormaEmVigor> modos) =
            await RelerComModosAsync(processo, reunidas, cancellationToken).ConfigureAwait(false);
        Dictionary<JulgamentoDeRecurso, DecisaoDoEncaminhamentoDaChamada> decisoes = [];
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso> aEscolher = SepararParaEscolha(reunidas, relidas, modos, decisoes);
        if (aEscolher.Count > 0) { await EscolherAsync(processo, aEscolher, decisoes, cancellationToken).ConfigureAwait(false); }
        return decisoes;
    }

    /// <summary>A situação de um recurso para a unidade, com a aptidão das bancas lida também no modo manual. Chame com as bancas travadas.</summary>
    internal async Task<RecursoDeChamadaParaAUnidade> LerParaAUnidadeAsync(
        Guid processo, JulgamentoDeRecurso julgamento, BancasDoRecurso? reunida, CancellationToken cancellationToken)
    {
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas = new() { [julgamento] = reunida };
        (Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> relidas, IReadOnlyDictionary<Guid, FormaEmVigor> modos) =
            await RelerComModosAsync(processo, reunidas, cancellationToken).ConfigureAwait(false);
        Dictionary<JulgamentoDeRecurso, RecursoDeChamadaParaAUnidade> resultado =
            await MontarParaAUnidadeAsync(processo, reunidas, relidas, modos, cancellationToken).ConfigureAwait(false);
        return resultado[julgamento];
    }

    internal async Task<Dictionary<JulgamentoDeRecurso, RecursoDeChamadaParaAUnidade>> LerParaConsultaAsync(
        Guid processo, IReadOnlyList<JulgamentoDeRecurso> julgamentos, CancellationToken cancellationToken)
    {
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas = await ReunirAsync(julgamentos, cancellationToken).ConfigureAwait(false);
        Guid[] primeiras = [.. reunidas.Values.Where(static b => b?.PrimeiraBancaDaAnalise is not null)
            .Select(static b => b!.PrimeiraBancaDaAnalise!.Value).Distinct().Order()];
        IReadOnlyDictionary<Guid, FormaEmVigor> modos = primeiras.Length == 0
            ? new Dictionary<Guid, FormaEmVigor>() : await formas.ObterEmVigorAsync(processo, primeiras, cancellationToken).ConfigureAwait(false);
        Dictionary<JulgamentoDeRecurso, RecursoDeChamadaParaAUnidade> resultado =
            await MontarParaAUnidadeAsync(processo, reunidas, reunidas, modos, cancellationToken).ConfigureAwait(false);
        return PreservarBancasDaConsulta(resultado, reunidas);
    }

    private static Dictionary<JulgamentoDeRecurso, RecursoDeChamadaParaAUnidade> PreservarBancasDaConsulta(
        Dictionary<JulgamentoDeRecurso, RecursoDeChamadaParaAUnidade> resultado,
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas) => resultado.ToDictionary(static par => par.Key,
            par => par.Value.Decisao.Situacao == SituacaoDoEncaminhamentoDaChamada.AnaliseNaoIdentificada
                ? new RecursoDeChamadaParaAUnidade(par.Value.Decisao, reunidas[par.Key], null) : par.Value);

    private async Task<Dictionary<JulgamentoDeRecurso, RecursoDeChamadaParaAUnidade>> MontarParaAUnidadeAsync(
        Guid processo, Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> antes, Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> depois,
        IReadOnlyDictionary<Guid, FormaEmVigor> modos, CancellationToken cancellationToken)
    {
        Dictionary<JulgamentoDeRecurso, DecisaoDoEncaminhamentoDaChamada?> esperas = antes.ToDictionary(
            static par => par.Key, par => Espera(par.Value, depois[par.Key], modos));
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso> precisam = depois.Where(par =>
            esperas[par.Key] is null or { Situacao: SituacaoDoEncaminhamentoDaChamada.UnidadeEscolheABanca })
            .ToDictionary(static par => par.Key, static par => par.Value!);
        LeituraDaAptidao leitura = await aptidao.LerAsync(processo, precisam, cancellationToken).ConfigureAwait(false);
        return depois.ToDictionary(static par => par.Key, par => Montar(par.Key, par.Value, esperas[par.Key], leitura));
    }

    private static RecursoDeChamadaParaAUnidade Montar(JulgamentoDeRecurso julgamento, BancasDoRecurso? bancas,
        DecisaoDoEncaminhamentoDaChamada? espera, LeituraDaAptidao leitura)
    {
        if (espera is not null && espera.Situacao != SituacaoDoEncaminhamentoDaChamada.UnidadeEscolheABanca) { return new(espera, null, null); }
        AptidaoParaOJulgamento aptidaoLida = leitura.PorJulgamento[julgamento];
        return new(espera ?? Escolher(bancas!, aptidaoLida, leitura.SemDecisao), bancas, aptidaoLida);
    }

    private async Task<(Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> Relidas, IReadOnlyDictionary<Guid, FormaEmVigor> Modos)> RelerComModosAsync(
        Guid processo, IReadOnlyDictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas, CancellationToken cancellationToken)
    {
        Guid[] primeiras = [.. reunidas.Values.Where(static b => b?.PrimeiraBancaDaAnalise is not null)
            .Select(static b => b!.PrimeiraBancaDaAnalise!.Value).Distinct().Order()];
        foreach (Guid primeira in primeiras) { await formas.TravarAsync(processo, primeira, cancellationToken).ConfigureAwait(false); }
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> relidas = await bancas.RelerAsync(reunidas.Keys, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, FormaEmVigor> modos = primeiras.Length == 0
            ? new Dictionary<Guid, FormaEmVigor>() : await formas.ObterEmVigorAsync(processo, primeiras, cancellationToken).ConfigureAwait(false);
        return (relidas, modos);
    }

    private static Dictionary<JulgamentoDeRecurso, BancasDoRecurso> SepararParaEscolha(
        IReadOnlyDictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas,
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> relidas, IReadOnlyDictionary<Guid, FormaEmVigor> modos,
        Dictionary<JulgamentoDeRecurso, DecisaoDoEncaminhamentoDaChamada> decisoes)
    {
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso> aEscolher = [];
        foreach (KeyValuePair<JulgamentoDeRecurso, BancasDoRecurso?> par in reunidas)
        {
            DecisaoDoEncaminhamentoDaChamada? espera = Espera(par.Value, relidas[par.Key], modos);
            if (espera is not null) { decisoes[par.Key] = espera; }
            else { aEscolher[par.Key] = relidas[par.Key]!; }
        }
        return aEscolher;
    }

    private static bool Mudaram(BancasDoRecurso? antes, BancasDoRecurso? depois) =>
        antes is null ? depois is not null : depois is null
        || antes.PrimeiraBancaDaAnalise != depois.PrimeiraBancaDaAnalise
        || !antes.Declaradas.SetEquals(depois.Declaradas)
        || !antes.QueAtendem.Select(static banca => banca.Id).SequenceEqual(depois.QueAtendem.Select(static banca => banca.Id));

    private static DecisaoDoEncaminhamentoDaChamada? Espera(
        BancasDoRecurso? antes, BancasDoRecurso? bancas, IReadOnlyDictionary<Guid, FormaEmVigor> modos)
    {
        if (Mudaram(antes, bancas)) { return DecisaoDoEncaminhamentoDaChamada.Aguarda(SituacaoDoEncaminhamentoDaChamada.BancasMudaram); }
        if (bancas is null) { return DecisaoDoEncaminhamentoDaChamada.Aguarda(SituacaoDoEncaminhamentoDaChamada.ConvocacaoNaoEncontrada); }
        if (bancas.PrimeiraBancaDaAnalise is not { } primeira) { return DecisaoDoEncaminhamentoDaChamada.Aguarda(SituacaoDoEncaminhamentoDaChamada.AnaliseNaoIdentificada); }
        if (modos[primeira].Forma != FormaDeEncaminhamento.Automatica) { return DecisaoDoEncaminhamentoDaChamada.Aguarda(SituacaoDoEncaminhamentoDaChamada.UnidadeEscolheABanca); }
        return null;
    }

    private async Task EscolherAsync(Guid processo, Dictionary<JulgamentoDeRecurso, BancasDoRecurso> bancas,
        Dictionary<JulgamentoDeRecurso, DecisaoDoEncaminhamentoDaChamada> decisoes, CancellationToken cancellationToken)
    {
        LeituraDaAptidao leitura = await aptidao.LerAsync(processo, bancas, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, int> carga = new(leitura.SemDecisao);
        foreach (KeyValuePair<JulgamentoDeRecurso, BancasDoRecurso> par in bancas)
        {
            DecisaoDoEncaminhamentoDaChamada decisao = Escolher(par.Value, leitura.PorJulgamento[par.Key], carga);
            decisoes[par.Key] = decisao;
            if (decisao.Banca is { } id) { carga[id] = carga.GetValueOrDefault(id) + 1; }
        }
    }

    private static DecisaoDoEncaminhamentoDaChamada Escolher(
        BancasDoRecurso bancas, AptidaoParaOJulgamento aptidao, IReadOnlyDictionary<Guid, int> carga)
    {
        bool algumaApta = aptidao.Bancas.Any(static banca => banca.Apta);
        if (algumaApta && aptidao.Parecer?.Situacao == SituacaoDoParecerDaDecisao.Desconhecido)
        {
            return DecisaoDoEncaminhamentoDaChamada.Aguarda(SituacaoDoEncaminhamentoDaChamada.QuemAvaliouDesconhecido);
        }
        ResultadoDaEscolhaDaBanca escolha = EscolhaAutomaticaDaBancaDoRecurso.Escolher(
            aptidao.Bancas, bancas.Dedicadas, bancas.Declaracao, aptidao.Parecer?.Parecer?.BancaId, carga);
        return escolha.Situacao switch
        {
            SituacaoDaEscolhaDaBanca.Escolhida => DecisaoDoEncaminhamentoDaChamada.Escolhida(escolha.BancaId!.Value, bancas.VersaoConfiguracaoId),
            SituacaoDaEscolhaDaBanca.SemBancaApta => DecisaoDoEncaminhamentoDaChamada.Aguarda(SituacaoDoEncaminhamentoDaChamada.SemBancaApta),
            _ => DecisaoDoEncaminhamentoDaChamada.Aguarda(SituacaoDoEncaminhamentoDaChamada.DestinoNaoDefinido),
        };
    }
}

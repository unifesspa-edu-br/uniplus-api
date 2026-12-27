namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As bancas que atendem a pessoa, na ordem da declaração, com a aptidão de cada uma, e o que se sabe do último parecer.</summary>
/// <param name="Parecer">Nulo quando as bancas são dedicadas ao recurso, porque ali o parecer não entra na escolha.</param>
internal sealed record AptidaoParaOJulgamento(IReadOnlyList<BancaParaRecurso> Bancas, ParecerDaDecisaoContestada? Parecer);

internal sealed record LeituraDaAptidao(
    IReadOnlyDictionary<JulgamentoDeRecurso, AptidaoParaOJulgamento> PorJulgamento, IReadOnlyDictionary<Guid, int> SemDecisao);

/// <summary>Lê a aptidão das bancas. Quem vai gravar trava as bancas antes desta leitura.</summary>
public sealed class AptidaoDasBancasDoRecurso(
    IComposicaoDaBancaRepository composicoes, ICadastroDaBancaRepository cadastros, QuemAvaliouAPessoa quemAvaliou,
    IJulgamentosDeRecurso julgamentos, TimeProvider relogio)
{
    internal async Task<LeituraDaAptidao> LerAsync(Guid processoId,
        IReadOnlyDictionary<JulgamentoDeRecurso, BancasDoRecurso> bancas, CancellationToken cancellationToken)
    {
        if (bancas.Count == 0) { return new(new Dictionary<JulgamentoDeRecurso, AptidaoParaOJulgamento>(), new Dictionary<Guid, int>()); }
        Guid[] ids = [.. bancas.Values.SelectMany(static item => item.QueAtendem).Select(static banca => banca.Id).Distinct()];
        DateTimeOffset instante = relogio.GetUtcNow();
        IReadOnlySet<Guid> encerradas = await cadastros.ListarEncerradasAsync(processoId, ids, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, ComposicaoDaBanca> composicao = await LerComposicoesAsync(ids, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, QuemAvaliou> quem = await LerQuemAvaliouAsync(bancas, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ParecerDaDecisaoContestada> pareceres = await LerPareceresAsync(bancas, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, int> carga = await julgamentos.ContarSemDecisaoPorBancaAsync(processoId, ids, cancellationToken).ConfigureAwait(false);
        DadosLidos dados = new(encerradas, composicao, quem, instante);
        return new(bancas.ToDictionary(static par => par.Key, par => Preparar(par.Key, par.Value, dados, pareceres)), carga);
    }

    private async Task<Dictionary<Guid, ComposicaoDaBanca>> LerComposicoesAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        Dictionary<Guid, ComposicaoDaBanca> lidas = [];
        foreach (Guid id in ids) { lidas[id] = await composicoes.ObterDaBancaAsync(id, cancellationToken).ConfigureAwait(false); }
        return lidas;
    }

    private async Task<IReadOnlyDictionary<Guid, QuemAvaliou>> LerQuemAvaliouAsync(
        IReadOnlyDictionary<JulgamentoDeRecurso, BancasDoRecurso> bancas, CancellationToken cancellationToken)
    {
        DecisaoAConferir[] decisoes = [.. bancas.Where(static par => par.Value.QueAtendem.Any(
            static banca => banca.ImpedeQuemAvaliouDeJulgarORecurso == true)).Select(Decisao)];
        return decisoes.Length == 0 ? new Dictionary<Guid, QuemAvaliou>()
            : await quemAvaliou.ObterAsync(decisoes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyDictionary<Guid, ParecerDaDecisaoContestada>> LerPareceresAsync(
        IReadOnlyDictionary<JulgamentoDeRecurso, BancasDoRecurso> bancas, CancellationToken cancellationToken)
    {
        DecisaoAConferir[] decisoes = [.. bancas.Where(static par => !par.Value.Dedicadas).Select(Decisao)];
        return decisoes.Length == 0 ? new Dictionary<Guid, ParecerDaDecisaoContestada>()
            : await quemAvaliou.UltimoParecerAsync(decisoes, cancellationToken).ConfigureAwait(false);
    }

    private static DecisaoAConferir Decisao(KeyValuePair<JulgamentoDeRecurso, BancasDoRecurso> par) =>
        new(par.Key, par.Value.VersaoConfiguracaoId, par.Value.Configuracao);

    private static AptidaoParaOJulgamento Preparar(JulgamentoDeRecurso julgamento, BancasDoRecurso bancas,
        DadosLidos dados, IReadOnlyDictionary<Guid, ParecerDaDecisaoContestada> pareceres) =>
        new([.. bancas.QueAtendem.Select(banca => PrepararBanca(banca, julgamento, dados))],
            bancas.Dedicadas ? null : pareceres[julgamento.Id]);

    private static BancaParaRecurso PrepararBanca(BancaDeclarada banca, JulgamentoDeRecurso julgamento, DadosLidos dados)
    {
        ComposicaoDaBanca composicao = dados.Composicoes[banca.Id];
        // Para categorias específicas não se sabe o que a pessoa comprova.
        bool pronta = banca.CandidatosAtendidos.Count == 0 && composicao.ProntaParaReceberConvocados(
            ComposicaoDeclarada.De(banca.Tipo.Papel, banca.Regra), dados.Instante);
        bool impedida = banca.ImpedeQuemAvaliouDeJulgarORecurso == true && ConferenciaDoImpedimentoDaBanca.Calcular(
            dados.Quem[julgamento.Id], LugaresDaBanca.Em(composicao, dados.Instante)) != ImpedimentoDaBanca.Nenhum;
        return new(banca.Id, dados.Encerradas.Contains(banca.Id), pronta, impedida);
    }

    private sealed record DadosLidos(IReadOnlySet<Guid> Encerradas, IReadOnlyDictionary<Guid, ComposicaoDaBanca> Composicoes,
        IReadOnlyDictionary<Guid, QuemAvaliou> Quem, DateTimeOffset Instante);
}

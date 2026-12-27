namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Reúne o que a banca precisa para atuar em um julgamento: a regra de deliberação e os motivos da versão que o rege, o fim do
/// prazo de recurso, os lugares da banca e a pessoa que faz o pedido e, onde uma só pessoa decide, a designação dela e a forma
/// de atribuição da banca. Chame depois de conferir a autorização.
/// </summary>
public sealed class MontagemDaAtuacaoNoJulgamento(ConfiguracaoVigenteDoProcesso versoes, IPrazoDeRecursoRepository prazos,
    IComposicaoDaBancaRepository composicoes, IDesignacoesDeQuemAvaliaRepository designacoes,
    IMotivoDeDecisaoDoProcessoRepository motivos, IUserContext usuario, QuemAvaliouAPessoa quemAvaliou)
{
    // A versão publicada não muda, e um pedido a consulta mais de uma vez.
    private readonly Dictionary<Guid, ConfiguracaoVigente> _regentes = [];

    // Os lugares são os da banca de quem age, conferida no acesso, para o julgamento recusar a que não é a do
    // encaminhamento; a regra de deliberação é a da banca do encaminhamento.
    internal async Task<CondicoesDoJulgamento> MontarAsync(
        JulgamentoDeRecurso julgamento, Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(julgamento);
        EncaminhamentoDoRecurso encaminhamento = EncaminhamentoDe(julgamento);
        ConfiguracaoVigente regente = await LerRegenteAsync(julgamento.ProcessoSeletivoId, encaminhamento.VersaoRegenteId, cancellationToken).ConfigureAwait(false);
        DateTimeOffset fimDoPrazo = (await ListarFinsDoPrazoAsync([julgamento], cancellationToken).ConfigureAwait(false))[julgamento.Id];
        ImpedimentoDaBanca impedimento = (await ConferirImpedimentoAsync(bancaId, [julgamento], instante, cancellationToken)
            .ConfigureAwait(false)).GetValueOrDefault(julgamento.Id);
        AtuacaoNoJulgamento? atuacao = impedimento == ImpedimentoDaBanca.Nenhum && BancaQueJulga(regente.Configuracao, encaminhamento.BancaId) is { } banca
            ? await MontarAtuacaoAsync(bancaId, banca, fimDoPrazo, instante, cancellationToken).ConfigureAwait(false)
            : null;
        return new(regente.NumeroDaVersao, fimDoPrazo, atuacao) { BancaImpedida = impedimento == ImpedimentoDaBanca.Impedida };
    }

    /// <summary>
    /// O fim do prazo de recurso de cada julgamento, pelo identificador dele: o que termina por último entre os recursos que ele
    /// reúne. Os julgamentos precisam vir com os recursos.
    /// </summary>
    internal async Task<IReadOnlyDictionary<Guid, DateTimeOffset>> ListarFinsDoPrazoAsync(
        IReadOnlyList<JulgamentoDeRecurso> julgamentos, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> dasDecisoes = await prazos.ObterPrazosDasDecisoesAsync(
            [.. julgamentos.SelectMany(static julgamento => julgamento.Recursos).Select(static recurso => recurso.DecisaoRecorridaId)],
            cancellationToken).ConfigureAwait(false);
        return julgamentos.ToDictionary(static julgamento => julgamento.Id, julgamento => julgamento.FimDoPrazo(dasDecisoes));
    }

    /// <summary>
    /// Para cada julgamento sem decisão em que a banca declara o impedimento de quem avaliou, se ela pode julgá-lo; os demais
    /// ficam fora do resultado. Depois da decisão não há o que distribuir, atribuir nem julgar, e a banca continua vendo o que
    /// decidiu. Os julgamentos precisam vir com os encaminhamentos e a decisão.
    /// </summary>
    internal async Task<IReadOnlyDictionary<Guid, ImpedimentoDaBanca>> ConferirImpedimentoAsync(
        Guid bancaId, IReadOnlyList<JulgamentoDeRecurso> julgamentos, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        List<DecisaoAConferir> queDeclaram = await ComImpedimentoDeclaradoAsync(julgamentos, cancellationToken).ConfigureAwait(false);
        if (queDeclaram.Count == 0) { return new Dictionary<Guid, ImpedimentoDaBanca>(); }

        IReadOnlyDictionary<Guid, QuemAvaliou> quem = await quemAvaliou.ObterAsync(queDeclaram, cancellationToken).ConfigureAwait(false);
        LugaresDaBanca lugares = await LerLugaresAsync(bancaId, instante, cancellationToken).ConfigureAwait(false);
        return queDeclaram.ToDictionary(
            static decisao => decisao.Julgamento.Id, decisao => Impedimento(quem[decisao.Julgamento.Id], lugares));
    }

    /// <summary>
    /// Os motivos que o processo escolheu na versão que rege o julgamento. A consulta os oferece e a decisão os aceita.
    /// </summary>
    internal async Task<IReadOnlyList<MotivoDeDecisaoDoProcesso>> ListarMotivosAsync(
        JulgamentoDeRecurso julgamento, int numeroDaVersaoRegente, CancellationToken cancellationToken) =>
        await motivos.ListarDaVersaoPublicadaAsync(julgamento.ProcessoSeletivoId, numeroDaVersaoRegente, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"A versão {numeroDaVersaoRegente}, que rege o julgamento {julgamento.Id}, não está publicada.");

    /// <summary>
    /// Entre as versões que regem os julgamentos informados, aquelas em que uma só pessoa decide os recursos da banca. Cada
    /// versão é lida uma vez.
    /// </summary>
    internal async Task<IReadOnlySet<Guid>> ListarVersoesDeUmaSoPessoaAsync(
        Guid processoSeletivoId, Guid bancaId, IEnumerable<Guid> versoesRegentes, CancellationToken cancellationToken)
    {
        HashSet<Guid> deUmaSoPessoa = [];
        foreach (Guid versaoId in versoesRegentes.Distinct())
        {
            ConfiguracaoVigente regente = await LerRegenteAsync(processoSeletivoId, versaoId, cancellationToken).ConfigureAwait(false);
            if (BancaQueJulga(regente.Configuracao, bancaId)?.Regra is { AtoIndividualSemVotacao: true }) { deUmaSoPessoa.Add(versaoId); }
        }

        return deUmaSoPessoa;
    }

    /// <summary>
    /// O nome da fase ou da etapa de cada decisão contestada, como na versão que rege o julgamento, pelo identificador do
    /// julgamento. Os julgamentos precisam vir com os encaminhamentos.
    /// </summary>
    internal async Task<IReadOnlyDictionary<Guid, string>> ListarNomesDasAnalisesAsync(
        Guid processoSeletivoId, IReadOnlyList<JulgamentoDeRecurso> julgamentos, CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> nomes = [];
        foreach (JulgamentoDeRecurso julgamento in julgamentos)
        {
            ConfiguracaoVigente regente = await LerRegenteAsync(
                processoSeletivoId, EncaminhamentoDe(julgamento).VersaoRegenteId, cancellationToken).ConfigureAwait(false);
            nomes[julgamento.Id] = ResultadoRecorrivel.NomeNaConfiguracao(regente.Configuracao, julgamento.Contestada.Lugar);
        }

        return nomes;
    }

    /// <summary>A designação de quem faz o pedido em exercício na banca, ou nula quando não está em exercício.</summary>
    internal async Task<Guid?> ObterDesignacaoDeQuemAtuaAsync(Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        (await designacoes.ObterEmExercicioAsync(bancaId, QuemAtua(), instante, cancellationToken).ConfigureAwait(false))?.Id;

    private PessoaDaBanca QuemAtua() => GravacaoDaComposicao.Autor(usuario, usuario.NomeCompleto);

    private static EncaminhamentoDoRecurso EncaminhamentoDe(JulgamentoDeRecurso julgamento) =>
        julgamento.EncaminhamentoAtual
            ?? throw new InvalidOperationException($"O julgamento {julgamento.Id} não foi encaminhado a uma banca.");

    // A versão que rege o julgamento é publicada e não muda. Se não se deixa ler, é defeito.
    private async Task<ConfiguracaoVigente> LerRegenteAsync(Guid processoSeletivoId, Guid versaoRegenteId, CancellationToken cancellationToken)
    {
        if (_regentes.TryGetValue(versaoRegenteId, out ConfiguracaoVigente? jaLida)) { return jaLida; }

        Result<ConfiguracaoVigente> lida = await versoes.LerDaVersaoAsync(processoSeletivoId, versaoRegenteId, cancellationToken).ConfigureAwait(false);
        return _regentes[versaoRegenteId] = lida.Value
            ?? throw new InvalidOperationException($"A versão {versaoRegenteId}, que rege o julgamento, não pôde ser lida ({lida.Error?.Code}).");
    }

    private async Task<List<DecisaoAConferir>> ComImpedimentoDeclaradoAsync(
        IReadOnlyList<JulgamentoDeRecurso> julgamentos, CancellationToken cancellationToken)
    {
        List<DecisaoAConferir> declaram = [];
        foreach (JulgamentoDeRecurso julgamento in julgamentos.Where(static julgamento => julgamento.Decisao is null))
        {
            EncaminhamentoDoRecurso encaminhamento = EncaminhamentoDe(julgamento);
            ConfiguracaoVigente regente = await LerRegenteAsync(
                julgamento.ProcessoSeletivoId, encaminhamento.VersaoRegenteId, cancellationToken).ConfigureAwait(false);
            if (Declarada(regente.Configuracao, encaminhamento.BancaId) is { ImpedeQuemAvaliouDeJulgarORecurso: true })
            {
                declaram.Add(new(julgamento, encaminhamento.VersaoRegenteId, regente.Configuracao));
            }
        }

        return declaram;
    }

    private static ImpedimentoDaBanca Impedimento(QuemAvaliou quem, LugaresDaBanca lugares) => quem switch
    {
        _ when quem.IntegraABanca(lugares) => ImpedimentoDaBanca.Impedida,
        { EhConhecido: false } => ImpedimentoDaBanca.SemSaberQuemAvaliou,
        _ => ImpedimentoDaBanca.Nenhum,
    };

    private async Task<AtuacaoNoJulgamento> MontarAtuacaoAsync(
        Guid bancaId, BancaDeclarada banca, DateTimeOffset fimDoPrazo, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        PessoaDaBanca pessoa = QuemAtua();
        LugaresDaBanca lugares = await LerLugaresAsync(bancaId, instante, cancellationToken).ConfigureAwait(false);
        AtuacaoNoJulgamento atuacao = new(new(pessoa, lugares, banca.Regra!, instante), fimDoPrazo) { Distribuicao = banca.Distribuicao };
        return atuacao.UmaSoPessoaDecide
            ? atuacao with
            {
                DesignacaoDeQuemAtuaId = await ObterDesignacaoDeQuemAtuaAsync(bancaId, instante, cancellationToken).ConfigureAwait(false),
            }
            : atuacao;
    }

    private async Task<LugaresDaBanca> LerLugaresAsync(Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        LugaresDaBanca.Em(await composicoes.ObterDaBancaAsync(bancaId, cancellationToken).ConfigureAwait(false), instante);

    /// <summary>A banca com a regra de deliberação que o sistema sabe aplicar; fica de fora a que a versão regente não tem.</summary>
    private static BancaDeclarada? BancaQueJulga(ConfiguracaoPublicada configuracao, Guid bancaId)
    {
        BancaDeclarada? banca = Declarada(configuracao, bancaId);
        return banca is { Regra: { } regra } && (regra.AtoIndividualSemVotacao || ContagemDosVotos.Atende(regra)) ? banca : null;
    }

    private static BancaDeclarada? Declarada(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        BancasDeclaradasNaConfiguracao.Das(configuracao).FirstOrDefault(declarada => declarada.Id == bancaId);
}

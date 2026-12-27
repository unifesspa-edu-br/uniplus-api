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
    IMotivoDeDecisaoDoProcessoRepository motivos, IUserContext usuario)
{
    // Os lugares são os da banca de quem age, conferida no acesso, para o julgamento recusar a que não é a do
    // encaminhamento; a regra de deliberação é a da banca do encaminhamento.
    internal async Task<CondicoesDoJulgamento> MontarAsync(
        JulgamentoDeRecurso julgamento, Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(julgamento);
        EncaminhamentoDoRecurso encaminhamento = julgamento.EncaminhamentoAtual
            ?? throw new InvalidOperationException($"O julgamento {julgamento.Id} não foi encaminhado a uma banca.");
        ConfiguracaoVigente regente = await LerRegenteAsync(julgamento.ProcessoSeletivoId, encaminhamento.VersaoRegenteId, cancellationToken).ConfigureAwait(false);
        DateTimeOffset fimDoPrazo = await LerFimDoPrazoAsync(julgamento, cancellationToken).ConfigureAwait(false);
        AtuacaoNoJulgamento? atuacao = BancaQueJulga(regente.Configuracao, encaminhamento.BancaId) is { Regra: { } regra } banca
            ? await MontarAtuacaoAsync(bancaId, regra, banca.Distribuicao, fimDoPrazo, instante, cancellationToken).ConfigureAwait(false)
            : null;
        return new(regente.NumeroDaVersao, fimDoPrazo, atuacao);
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

    /// <summary>A designação de quem faz o pedido em exercício na banca, ou nula quando não está em exercício.</summary>
    internal async Task<Guid?> ObterDesignacaoDeQuemAtuaAsync(Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        (await designacoes.ObterEmExercicioAsync(bancaId, QuemAtua(), instante, cancellationToken).ConfigureAwait(false))?.Id;

    private PessoaDaBanca QuemAtua() => GravacaoDaComposicao.Autor(usuario, usuario.NomeCompleto);

    // A versão que rege o julgamento é publicada e não muda. Se não se deixa ler, é defeito.
    private async Task<ConfiguracaoVigente> LerRegenteAsync(Guid processoSeletivoId, Guid versaoRegenteId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await versoes.LerDaVersaoAsync(processoSeletivoId, versaoRegenteId, cancellationToken).ConfigureAwait(false);
        return lida.Value
            ?? throw new InvalidOperationException($"A versão {versaoRegenteId}, que rege o julgamento, não pôde ser lida ({lida.Error?.Code}).");
    }

    private async Task<DateTimeOffset> LerFimDoPrazoAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken) =>
        julgamento.FimDoPrazo(await prazos.ObterPrazosDasDecisoesAsync(
            [.. julgamento.Recursos.Select(static recurso => recurso.DecisaoRecorridaId)], cancellationToken).ConfigureAwait(false));

    private async Task<AtuacaoNoJulgamento> MontarAtuacaoAsync(Guid bancaId, RegraDeDeliberacao regra,
        DistribuicaoDosCadastrosDaBanca distribuicao, DateTimeOffset fimDoPrazo, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        PessoaDaBanca pessoa = QuemAtua();
        LugaresDaBanca lugares = await LerLugaresAsync(bancaId, instante, cancellationToken).ConfigureAwait(false);
        AtuacaoNoJulgamento atuacao = new(new(pessoa, lugares, regra, instante), fimDoPrazo) { Distribuicao = distribuicao };
        return atuacao.UmaSoPessoaDecide
            ? atuacao with
            {
                DesignacaoDeQuemAtuaId = await ObterDesignacaoDeQuemAtuaAsync(bancaId, instante, cancellationToken).ConfigureAwait(false),
            }
            : atuacao;
    }

    private async Task<LugaresDaBanca> LerLugaresAsync(Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        LugaresDaBanca.Em(await composicoes.ObterDaBancaAsync(bancaId, cancellationToken).ConfigureAwait(false), instante);

    /// <summary>
    /// A regra com que a banca delibera, quando o sistema sabe aplicá-la. Fica de fora a banca que a versão regente não tem e a
    /// que impede quem avaliou de julgar o recurso, porque ainda não se sabe quem avaliou.
    /// </summary>
    private static BancaDeclarada? BancaQueJulga(ConfiguracaoPublicada configuracao, Guid bancaId)
    {
        BancaDeclarada? banca = BancasDeclaradasNaConfiguracao.Das(configuracao).FirstOrDefault(declarada => declarada.Id == bancaId);
        return banca is { Regra: { } regra, ImpedeQuemAvaliouDeJulgarORecurso: not true }
            && (regra.AtoIndividualSemVotacao || ContagemDosVotos.Atende(regra)) ? banca : null;
    }
}

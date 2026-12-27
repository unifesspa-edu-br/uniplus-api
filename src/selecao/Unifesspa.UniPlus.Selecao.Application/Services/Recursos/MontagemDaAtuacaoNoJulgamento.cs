namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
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
/// prazo de recurso, os lugares da banca e a pessoa que faz o pedido. Chame depois de conferir a autorização.
/// </summary>
public sealed class MontagemDaAtuacaoNoJulgamento(ConfiguracaoVigenteDoProcesso versoes, IPrazoDeRecursoRepository prazos,
    IComposicaoDaBancaRepository composicoes, IMotivoDeDecisaoDoProcessoRepository motivos, IUserContext usuario)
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
        AtuacaoNoJulgamento? atuacao = RegraAtendida(regente.Configuracao, encaminhamento.BancaId) is { } regra
            ? new(new(GravacaoDaComposicao.Autor(usuario, usuario.NomeCompleto),
                await LerLugaresAsync(bancaId, instante, cancellationToken).ConfigureAwait(false), regra, instante), fimDoPrazo)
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

    private async Task<LugaresDaBanca> LerLugaresAsync(Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        LugaresDaBanca.Em(await composicoes.ObterDaBancaAsync(bancaId, cancellationToken).ConfigureAwait(false), instante);

    /// <summary>
    /// A regra com que a banca delibera, quando o sistema sabe aplicá-la. Fica de fora a banca que a versão regente não tem e a
    /// que impede quem avaliou de julgar o recurso, porque ainda não se sabe quem avaliou.
    /// </summary>
    private static RegraDeDeliberacao? RegraAtendida(ConfiguracaoPublicada configuracao, Guid bancaId)
    {
        BancaDeclarada? banca = configuracao.Cronograma.CronogramaFases.SelectMany(static fase => fase.Declaracao().Bancas.Declaradas)
            .Concat(configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Declaracao().Bancas.Declaradas))
            .FirstOrDefault(declarada => declarada.Id == bancaId);
        return banca is { Regra: { } regra, ImpedeQuemAvaliouDeJulgarORecurso: not true } && ContagemDosVotos.Atende(regra) ? regra : null;
    }
}

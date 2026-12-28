namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê a convocação da pessoa e a configuração da versão em que ela foi convocada, e diz que bancas podem julgar o recurso contra
/// o resultado da chamada. Guarda o que leu enquanto trata a mensagem, porque a mesma pessoa recorre de mais de uma decisão.
/// </summary>
public sealed class BancasDoRecursoDaChamada(IConvocacaoReader convocacoes, ConfiguracaoVigenteDoProcesso versoes)
{
    private readonly Dictionary<Guid, IReadOnlyList<ConvocacaoView>> _convocacoesPorInscricao = [];
    private readonly Dictionary<Guid, ConfiguracaoPublicada> _configuracoesPorVersao = [];

    internal async Task CarregarConvocacoesAsync(IEnumerable<JulgamentoDeRecurso> julgamentos, CancellationToken cancellationToken)
    {
        Guid[] inscricoes = [.. julgamentos.Select(static julgamento => julgamento.InscricaoId)
            .Distinct().Where(id => !_convocacoesPorInscricao.ContainsKey(id))];
        if (inscricoes.Length == 0) { return; }
        IReadOnlyList<ConvocacaoView> lidas = await convocacoes.DasInscricoesAsync(inscricoes, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, ConvocacaoView> porInscricao = lidas.ToLookup(static convocacao => convocacao.InscricaoId);
        foreach (Guid inscricao in inscricoes) { _convocacoesPorInscricao.Add(inscricao, [.. porInscricao[inscricao]]); }
    }

    internal async Task<Dictionary<JulgamentoDeRecurso, BancasDoRecurso?>> RelerAsync(
        IEnumerable<JulgamentoDeRecurso> julgamentos, CancellationToken cancellationToken)
    {
        _configuracoesPorVersao.Clear();
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> relidas = [];
        foreach (JulgamentoDeRecurso julgamento in julgamentos)
        {
            relidas[julgamento] = await LerAsync(julgamento, cancellationToken).ConfigureAwait(false);
        }
        return relidas;
    }

    /// <summary>As bancas do recurso, ou nulo quando a convocação da pessoa na chamada não é encontrada.</summary>
    /// <exception cref="InvalidOperationException">A versão da configuração da convocação não pôde ser lida.</exception>
    public async Task<BancasDoRecurso?> LerAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(julgamento);
        if (await ConvocacaoDoJulgamentoAsync(julgamento, cancellationToken).ConfigureAwait(false) is not { } convocacao) { return null; }

        ConfiguracaoPublicada configuracao = await DaVersaoAsync(
            julgamento.ProcessoSeletivoId, convocacao.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        (IReadOnlySet<BancaDeclarada> julgadoras, IReadOnlySet<Guid> declaradas) = EscolhaDaBancaDoRecurso.BancasDaAnalise(
            configuracao.Cronograma, configuracao.Avaliacao, julgamento.Contestada);
        Guid? primeira = PrimeiraBancaDaAnalise(configuracao, convocacao, julgamento);
        HashSet<Guid> paraTravar = [.. declaradas];
        if (primeira is { } bancaId) { paraTravar.Add(bancaId); }
        return new(convocacao.VersaoConfiguracaoId, EscolhaDaBancaDoRecurso.QueAtendemAPessoa(
            configuracao.Cronograma, configuracao.Avaliacao, convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo, julgadoras), paraTravar, primeira)
        { Configuracao = configuracao, GrupoDeVagasDaConvocacao = convocacao.GrupoDeVagasDeOrigem };
    }

    private static Guid? PrimeiraBancaDaAnalise(ConfiguracaoPublicada configuracao, ConvocacaoView convocacao, JulgamentoDeRecurso julgamento)
    {
        IReadOnlySet<BancaDeclarada> avaliadoras = EscolhaDaBancaDoRecurso.DeclaracoesDasAvaliadoras(configuracao.Cronograma, configuracao.Avaliacao, julgamento.Contestada);
        AnaliseComBancas[] analises = [.. AnaliseComBancas.Da(FaseDaChamada.Na(configuracao, convocacao.FaseChave), configuracao)
            .Where(analise => analise.Bancas.Any(banca => avaliadoras.Any(avaliadora => avaliadora.Id == banca.Id)))];
        if (analises.Length > 1)
        {
            IReadOnlyList<BancaDeclarada> atendem = EscolhaDaBancaDoRecurso.QueAtendemAPessoa(
                configuracao.Cronograma, configuracao.Avaliacao, convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo, avaliadoras);
            analises = [.. analises.Where(analise => analise.Bancas.Any(banca => atendem.Any(avaliadora => avaliadora.Id == banca.Id)))];
        }
        return analises is [var unica] ? unica.PrimeiraBancaId : null;
    }

    private async Task<ConvocacaoView?> ConvocacaoDoJulgamentoAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken)
    {
        if (!_convocacoesPorInscricao.TryGetValue(julgamento.InscricaoId, out IReadOnlyList<ConvocacaoView>? daInscricao))
        {
            daInscricao = await convocacoes.DaInscricaoAsync(julgamento.InscricaoId, cancellationToken).ConfigureAwait(false);
            _convocacoesPorInscricao.Add(julgamento.InscricaoId, daInscricao);
        }

        return daInscricao.SingleOrDefault(convocacao =>
            convocacao.ChamadaId == julgamento.ChamadaId && convocacao.ProcessoSeletivoId == julgamento.ProcessoSeletivoId);
    }

    private async Task<ConfiguracaoPublicada> DaVersaoAsync(Guid processoSeletivoId, Guid versaoId, CancellationToken cancellationToken)
    {
        if (_configuracoesPorVersao.TryGetValue(versaoId, out ConfiguracaoPublicada? lida)) { return lida; }

        Result<ConfiguracaoVigente> versao = await versoes.LerDaVersaoAsync(processoSeletivoId, versaoId, cancellationToken).ConfigureAwait(false);
        ConfiguracaoPublicada configuracao = versao.Value?.Configuracao ?? throw new InvalidOperationException(
            $"A versão {versaoId} da configuração do processo {processoSeletivoId} não pôde ser lida ({versao.Error?.Code}).");
        _configuracoesPorVersao.Add(versaoId, configuracao);
        return configuracao;
    }
}

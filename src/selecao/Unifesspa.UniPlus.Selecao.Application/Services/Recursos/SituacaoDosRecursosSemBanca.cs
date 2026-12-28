namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record RecursoComSituacao(RecursoQueAguardaBanca Recurso, OpcoesDoRecursoSemBanca Opcoes,
    BancasDoRecurso? BancasDaChamada, IReadOnlyList<BancaDeclarada> BancasForaDeChamada, Guid? BancaDoParecerId)
{
    internal ConfiguracaoPublicada? ConfiguracaoForaDeChamada { get; init; }

    // Traz a banca do parecer: não sai na impressão padrão.
    public override string ToString() => nameof(RecursoComSituacao);
}

/// <summary>Reúne as opções de encaminhamento dos recursos ainda sem banca em uma página.</summary>
public sealed class SituacaoDosRecursosSemBanca(
    IJulgamentosDeRecurso julgamentos, DistribuicaoDoRecursoDeChamada distribuicao, DestinoForaDeChamada destino,
    ICadastroDaBancaRepository cadastros, TimeProvider relogio)
{
    internal async Task<IReadOnlyList<RecursoComSituacao>> LerAsync(
        Guid processo, IReadOnlyList<RecursoQueAguardaBanca> daPagina, CancellationToken cancellationToken)
    {
        IReadOnlyList<JulgamentoDeRecurso> lidos = await julgamentos.ListarParaEncaminharAsync(
            processo, daPagina.Select(static recurso => recurso.JulgamentoId).ToArray(), cancellationToken).ConfigureAwait(false);
        JulgamentoDeRecurso[] deChamada = [.. lidos.Where(static julgamento => julgamento.ChamadaId is not null)];
        Dictionary<JulgamentoDeRecurso, RecursoDeChamadaParaAUnidade> chamadas = deChamada.Length == 0 ? []
            : await distribuicao.LerParaConsultaAsync(processo, deChamada, cancellationToken).ConfigureAwait(false);
        JulgamentoDeRecurso[] fora = [.. lidos.Where(static julgamento => julgamento.ChamadaId is null)];
        ConfiguracaoPublicada? vigente = fora.Length == 0 ? null
            : await destino.LerVigenteAsync(processo, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        Dictionary<JulgamentoDeRecurso, (IReadOnlyList<Guid> Possiveis, IReadOnlyList<BancaDeclarada> Bancas)> outras =
            fora.ToDictionary(static julgamento => julgamento, julgamento => BancasFora(julgamento, vigente));
        HashSet<Guid> encerradas = await LerEncerradasAsync(processo, chamadas, outras, cancellationToken).ConfigureAwait(false);
        return MontarPagina(daPagina, lidos, chamadas, outras, encerradas, vigente);
    }

    private static (IReadOnlyList<Guid> Possiveis, IReadOnlyList<BancaDeclarada> Bancas) BancasFora(
        JulgamentoDeRecurso julgamento, ConfiguracaoPublicada? vigente)
    {
        IReadOnlyList<Guid> possiveis = DestinoForaDeChamada.BancasPossiveis(julgamento, vigente);
        BancaDeclarada[] bancas = vigente is null ? [] : [.. EscolhaDaBancaDoRecurso.BancasDaAnalise(
            vigente.Cronograma, vigente.Avaliacao, julgamento.Contestada).Julgadoras.Where(banca => possiveis.Contains(banca.Id))];
        return (possiveis, bancas);
    }

    private async Task<HashSet<Guid>> LerEncerradasAsync(Guid processo,
        Dictionary<JulgamentoDeRecurso, RecursoDeChamadaParaAUnidade> chamadas,
        Dictionary<JulgamentoDeRecurso, (IReadOnlyList<Guid> Possiveis, IReadOnlyList<BancaDeclarada> Bancas)> outras,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. chamadas.Values.Where(static chamada => chamada.Bancas is not null)
            .SelectMany(static chamada => chamada.Bancas!.Declaradas)
            .Concat(outras.Values.SelectMany(static outra => outra.Possiveis)).Distinct()];
        return ids.Length == 0 ? new HashSet<Guid>()
            : (await cadastros.ListarEncerradasAsync(processo, ids, cancellationToken).ConfigureAwait(false)).ToHashSet();
    }

    private static List<RecursoComSituacao> MontarPagina(IReadOnlyList<RecursoQueAguardaBanca> pagina,
        IReadOnlyList<JulgamentoDeRecurso> lidos, Dictionary<JulgamentoDeRecurso, RecursoDeChamadaParaAUnidade> chamadas,
        Dictionary<JulgamentoDeRecurso, (IReadOnlyList<Guid> Possiveis, IReadOnlyList<BancaDeclarada> Bancas)> outras,
        HashSet<Guid> encerradas, ConfiguracaoPublicada? vigente)
    {
        Dictionary<Guid, JulgamentoDeRecurso> porId = lidos.ToDictionary(static julgamento => julgamento.Id);
        List<RecursoComSituacao> resultado = [];
        foreach (RecursoQueAguardaBanca recurso in pagina)
        {
            if (!porId.TryGetValue(recurso.JulgamentoId, out JulgamentoDeRecurso? julgamento)) { continue; }
            resultado.Add(chamadas.TryGetValue(julgamento, out RecursoDeChamadaParaAUnidade? chamada)
                ? DaChamada(recurso, chamada, encerradas)
                : new(recurso, OpcoesDoRecursoSemBanca.ForaDeChamada(outras[julgamento].Possiveis, encerradas),
                    null, outras[julgamento].Bancas, null)
                { ConfiguracaoForaDeChamada = vigente });
        }
        return resultado;
    }

    private static RecursoComSituacao DaChamada(RecursoQueAguardaBanca recurso,
        RecursoDeChamadaParaAUnidade chamada, HashSet<Guid> encerradas) =>
        new(recurso, OpcoesDoRecursoSemBanca.DaChamada(chamada, encerradas),
            chamada.Bancas, [], chamada.Aptidao?.Parecer?.Parecer?.BancaId);
}

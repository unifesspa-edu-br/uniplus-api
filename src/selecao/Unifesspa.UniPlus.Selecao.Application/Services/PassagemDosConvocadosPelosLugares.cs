namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Apura se cada convocado passa por cada lugar que recebe convocados. A modalidade em que ele foi convocado decide primeiro;
/// só se leem as respostas de quem ela não basta para decidir. Não grava.
/// </summary>
public sealed class PassagemDosConvocadosPelosLugares(IInscricaoRepository inscricoes, ApuracaoPorVersaoDoFormulario apuracao)
{
    /// <returns>Os convocados na ordem recebida; o lugar que a inscrição não permite decidir fica indeterminado.</returns>
    internal async Task<Result<IReadOnlyList<ConvocadoADistribuir>>> ApurarAsync(Guid processoSeletivoId, int numeroDaVersao,
        IReadOnlyList<LugarQueRecebeConvocados> lugares, IReadOnlyList<ConvocacaoAEncaminhar> convocacoes, CancellationToken cancellationToken)
    {
        Ternario[][] pelaModalidade = [.. convocacoes.Select(convocacao => PelaModalidade(lugares, convocacao.ModalidadeDeOrigem))];
        ILookup<Guid, string> aLer = convocacoes.Where((_, indice) => pelaModalidade[indice].Contains(Ternario.Indeterminado))
            .ToLookup(static convocacao => convocacao.InscricaoId, static convocacao => convocacao.ModalidadeDeOrigem);
        if (aLer.Count == 0) return Convocados(convocacoes, pelaModalidade);

        int[] pendentes = [.. Enumerable.Range(0, lugares.Count).Where(lugar => pelaModalidade.Any(passa => passa[lugar] == Ternario.Indeterminado))];
        Result<Dictionary<Guid, Result<IReadOnlyDictionary<string, IReadOnlyList<Ternario>>>>> lidas = await apuracao.ApurarAsync(
            processoSeletivoId, numeroDaVersao, await EnviadasAsync(processoSeletivoId, aLer, cancellationToken).ConfigureAwait(false),
            contexto => new PublicoDosLugaresNaVersaoFixada(contexto, [.. pendentes.Select(lugar => lugares[lugar])], aLer), cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<IReadOnlyList<ConvocadoADistribuir>>.Failure(lidas.Error!);

        CompletarComAsRespostas(pelaModalidade, convocacoes, pendentes, lidas.Value!);
        return Convocados(convocacoes, pelaModalidade);
    }

    private static Ternario[] PelaModalidade(IReadOnlyList<LugarQueRecebeConvocados> lugares, string modalidade) =>
        [.. lugares.Select(lugar => lugar.Recebe(PublicoDosLugaresNaVersaoFixada.SoAModalidade(modalidade)))];

    private async Task<IReadOnlyList<ResumoDaInscricaoDoProcesso>> EnviadasAsync(Guid processoSeletivoId, ILookup<Guid, string> aLer, CancellationToken cancellationToken)
    {
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes.ObterResumosAsync(
            processoSeletivoId, [.. aLer.Select(static porInscricao => porInscricao.Key)], new(false, false), cancellationToken).ConfigureAwait(false);
        return [.. resumos.Where(static resumo => resumo.Situacao == SituacaoInscricao.Enviada)];
    }

    private static void CompletarComAsRespostas(Ternario[][] passagens, IReadOnlyList<ConvocacaoAEncaminhar> convocacoes, int[] pendentes,
        Dictionary<Guid, Result<IReadOnlyDictionary<string, IReadOnlyList<Ternario>>>> lidas)
    {
        for (int indice = 0; indice < convocacoes.Count; indice++)
        {
            if (!passagens[indice].Contains(Ternario.Indeterminado)
                || !lidas.TryGetValue(convocacoes[indice].InscricaoId, out Result<IReadOnlyDictionary<string, IReadOnlyList<Ternario>>>? lida) || lida.IsFailure) continue;
            IReadOnlyList<Ternario> comAsRespostas = lida.Value![convocacoes[indice].ModalidadeDeOrigem];
            for (int pendente = 0; pendente < pendentes.Length; pendente++) passagens[indice][pendentes[pendente]] = comAsRespostas[pendente];
        }
    }

    private static Result<IReadOnlyList<ConvocadoADistribuir>> Convocados(IReadOnlyList<ConvocacaoAEncaminhar> convocacoes, Ternario[][] passagens) =>
        Result<IReadOnlyList<ConvocadoADistribuir>>.Success(
            [.. convocacoes.Select((convocacao, indice) => new ConvocadoADistribuir(convocacao.Posicao, convocacao.ModalidadeDeOrigem, passagens[indice]))]);
}

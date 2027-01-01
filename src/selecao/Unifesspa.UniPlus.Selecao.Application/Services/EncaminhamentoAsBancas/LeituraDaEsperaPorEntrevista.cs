namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record ConvocacaoEmEspera(ConvocacaoView Convocacao, DateTimeOffset Conclusao);

public sealed class LeituraDaEsperaPorEntrevista(IConvocacaoReader convocacoes, ConfiguracaoVigenteDoProcesso configuracoes,
    LeituraDosConvocadosNaIndicacao leitura, IEncaminhamentosDaConvocacaoRepository encaminhamentos)
{
    internal async Task<IReadOnlyList<ConvocacaoEmEspera>> ListarEsperaAsync(
        Guid chamadaId, Guid primeiraBancaDaAnaliseId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> convocadas = await convocacoes.DaChamadaAsync(chamadaId, cancellationToken).ConfigureAwait(false);
        if (convocadas.Count == 0) return [];
        ConvocacaoView primeira = convocadas[0];
        Result<ConfiguracaoVigente> resultado = await configuracoes.LerDaVersaoAsync(
            primeira.ProcessoSeletivoId, primeira.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) throw ConfiguracaoVigenteDoProcesso.FalhaDeLeitura(resultado.Error!);
        AnalisesDaChamada analises = AnalisesDaChamada.Na(resultado.Value!, primeira.FaseChave);
        AnaliseNoLugar? analise = analises.Com(primeiraBancaDaAnaliseId);
        return analise is null ? [] : await ListarAsync(convocadas, analises, analise, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<ConvocacaoEmEspera>> ListarAsync(IReadOnlyList<ConvocacaoView> convocadas,
        AnalisesDaChamada analises, AnaliseNoLugar analise, CancellationToken cancellationToken)
    {
        SituacaoDosConvocados situacoes = await leitura.SituacaoAsync(convocadas, cancellationToken).ConfigureAwait(false);
        ConvocacaoView[] aptas = [.. convocadas.Where(c => analise.Atende(c.GrupoDeVagasDeOrigem.ModalidadeCodigo)
            && situacoes.EnvioConcluido(c.Id, analise.Lugar) && !situacoes.TemBanca(c.Id, analise))];
        if (aptas.Length == 0) return [];
        IReadOnlyDictionary<Guid, Ternario> passagens = await leitura.PassamAsync(aptas, analise.Lugar,
            analises.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<PrimeiroEnvioDaConvocacao> envios = await encaminhamentos.ListarPrimeirosEnviosAsync(
            [.. aptas.Select(static c => c.Id)], cancellationToken).ConfigureAwait(false);
        return Ordenar([.. aptas.Where(c => passagens[c.Id] == Ternario.Verdadeiro)], analise, envios);
    }

    internal static IReadOnlyList<ConvocacaoEmEspera> Ordenar(IReadOnlyList<ConvocacaoView> convocadas,
        AnaliseNoLugar analise, IReadOnlyList<PrimeiroEnvioDaConvocacao> envios)
    {
        string[] obrigatorios = [.. analise.Lugar.FormulariosObrigatorios.Select(static f => f.Valor)];
        if (obrigatorios.Length == 0) throw new InvalidOperationException("A análise não tem formulário obrigatório para determinar a conclusão.");
        ILookup<Guid, PrimeiroEnvioDaConvocacao> porConvocacao = envios.ToLookup(static e => e.ConvocacaoId);
        return [.. convocadas.Select(c => new { Convocacao = c, Envios = porConvocacao[c.Id]
                .Where(e => obrigatorios.Contains(e.FormularioCodigo, StringComparer.Ordinal)).ToArray() })
            .Where(c => c.Envios.Length == obrigatorios.Length)
            .Select(c => new ConvocacaoEmEspera(c.Convocacao, c.Envios.Max(static e => e.Instante)))
            .OrderBy(static c => c.Conclusao).ThenBy(static c => c.Convocacao.Id)];
    }
}

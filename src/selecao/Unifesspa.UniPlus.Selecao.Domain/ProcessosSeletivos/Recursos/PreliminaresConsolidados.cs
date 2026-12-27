namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um resultado preliminar que sai consolidado por chamada e as bancas que avaliam o mérito dele.</summary>
/// <param name="ItemId">O item do edital, na versão publicada.</param>
public sealed record PreliminarConsolidado(Guid ItemId, string AtoCodigo, Guid FaseId, IReadOnlyList<Guid> BancasDeMeritoIds);

/// <summary>Um resultado definitivo e os preliminares consolidados que ele reúne.</summary>
public sealed record DefinitivoConsolidado(Guid ItemId, string AtoCodigo, Guid FaseId, IReadOnlyList<PreliminarConsolidado> Preliminares);

/// <summary>
/// Os resultados preliminares que a versão publicada prevê consolidados por chamada: os das fases organizadas em chamadas, e
/// das etapas delas, cujo recurso é aberto contra o resultado consolidado.
/// </summary>
public static class PreliminaresConsolidados
{
    /// <summary>O definitivo da chamada quando todos os preliminares esperados são consolidados nela.</summary>
    public static DefinitivoConsolidado? DefinitivoDaFaseDaChamada(ConfiguracaoPublicada configuracao, string faseChave, Guid produtoId)
    {
        IReadOnlyList<PreliminarConsolidado> consolidados = DaFaseDaChamada(configuracao, faseChave);
        IProdutoPublicado? produto = configuracao.Cronograma.CronogramaFases.SelectMany(static fase => fase.Produtos.Cast<IProdutoPublicado>())
            .Concat(configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Produtos.Cast<IProdutoPublicado>()))
            .FirstOrDefault(item => item.Id == produtoId && item.Papel == PapelDaPublicacaoPrevista.Definitivo);
        if (produto is null)
        {
            return null;
        }

        IReadOnlyList<Guid> esperados = PreliminaresDaMateria.Esperados(configuracao, produtoId);
        PreliminarConsolidado[] preliminares = [.. consolidados.Where(item => esperados.Contains(item.ItemId))];
        return esperados.Count > 0 && esperados.All(id => preliminares.Any(item => item.ItemId == id))
            ? new(produto.Id, produto.AtoCodigo, preliminares[0].FaseId, preliminares) : null;
    }

    /// <summary>Os da fase de chave informada, que é como a chamada identifica a fase dela.</summary>
    public static IReadOnlyList<PreliminarConsolidado> DaFaseDaChamada(ConfiguracaoPublicada configuracao, string faseChave)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return [.. configuracao.Cronograma.CronogramaFases
            .Where(fase => fase.OrganizadaEmChamadas && string.Equals(fase.Chave.Valor, faseChave, StringComparison.Ordinal))
            .SelectMany(fase => DaFase(configuracao, fase))];
    }

    // O resultado da fase reúne as bancas dela e das etapas dela; o de uma etapa, só as da etapa.
    private static IEnumerable<PreliminarConsolidado> DaFase(ConfiguracaoPublicada configuracao, FaseCronograma fase)
    {
        EtapaProcesso[] etapas = [.. configuracao.Avaliacao.Etapas.Where(etapa => string.Equals(etapa.FaseCodigo, fase.Codigo, StringComparison.Ordinal))];
        Guid[] bancasDaFase = [.. DeMerito(fase), .. etapas.SelectMany(DeMerito)];

        return Consolidados(configuracao, fase.Produtos)
            .Select(item => new PreliminarConsolidado(item.Id, item.AtoCodigo, fase.Id, bancasDaFase))
            .Concat(etapas.SelectMany(etapa => Consolidados(configuracao, etapa.Produtos)
                .Select(item => new PreliminarConsolidado(item.Id, item.AtoCodigo, fase.Id, [.. DeMerito(etapa)]))));
    }

    private static IEnumerable<IProdutoPublicado> Consolidados(ConfiguracaoPublicada configuracao, IEnumerable<IProdutoPublicado> itens) =>
        itens.Where(item => item.Papel == PapelDaPublicacaoPrevista.Preliminar
            && RecursoContraOResultado.Do(configuracao, item.Id)?.Parametros.FormaDeAbertura == FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);

    private static IEnumerable<Guid> DeMerito(FaseCronograma fase) => fase.BancasRequeridas.Where(static banca => banca.Tipo.AvaliaOMerito).Select(static banca => banca.Id);

    private static IEnumerable<Guid> DeMerito(EtapaProcesso etapa) => etapa.Bancas.Where(static banca => banca.Tipo.AvaliaOMerito).Select(static banca => banca.Id);
}

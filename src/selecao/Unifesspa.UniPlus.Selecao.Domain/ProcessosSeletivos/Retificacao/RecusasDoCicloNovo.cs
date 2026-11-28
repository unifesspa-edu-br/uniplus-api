namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As duas recusas do ciclo novo, com o texto que cita o tipo de ato pelo nome e o lugar do item pelo nome, nunca pelo código.</summary>
internal sealed record RecusasDoCicloNovo(
    IReadOnlyCollection<FaseCronograma> fasesDaBase,
    IReadOnlyCollection<EtapaProcesso> etapasDaBase,
    NomesDosTiposDeAto nomes)
{
    /// <summary>O piso que o pedido não declarou, sem campo, pelo código do tipo de ato e depois pela identidade do item.</summary>
    internal IEnumerable<FieldError> DoPisoNaoDeclarado(IEnumerable<IdentidadeDoItemDoEdital> piso, IReadOnlySet<IdentidadeDoItemDoEdital> declarados) =>
        piso.Where(item => !declarados.Contains(item))
            .OrderBy(static item => item.AtoCodigo, StringComparer.Ordinal)
            .ThenBy(static item => item.Chave, StringComparer.Ordinal)
            .Select(item => new FieldError(
                null,
                new DomainError(
                    RetificacaoErrorCodes.CicloNovoNaoDeclarado,
                    $"A retificação muda a regra ou os dados de entrada {PreliminarCitado(nomes.NomeDe(item.AtoCodigo))}, que já foi publicado {LugarDe(item)}, "
                    + "e exige declarar o novo ciclo no pedido: o novo preliminar é publicado antes do definitivo.")));

    /// <summary>O declarado sem preliminar publicado e aberto, no item do pedido e na ordem do pedido.</summary>
    internal IEnumerable<FieldError> DosDeclaradosSemCicloAberto(CiclosNovosDeclarados declarados, IReadOnlySet<IdentidadeDoItemDoEdital> abertos) =>
        declarados.Itens
            .Where(item => item.ItemNaVersao(fasesDaBase, etapasDaBase) is not { } identidade || !abertos.Contains(identidade))
            .OrderBy(static item => item.Posicao)
            .Select(item => new FieldError(
                item.Caminho,
                new DomainError(
                    RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto,
                    $"O ciclo novo declarado no pedido para {ResultadoCitado(nomes.NomeDe(item.AtoCodigo))} não tem resultado preliminar publicado com o ciclo aberto: "
                    + "o preliminar não foi publicado, o definitivo já o fechou, o item não existe na versão publicada ou foi declarado como definitivo. Retire o item dos ciclos novos.")));

    private static string PreliminarCitado(string? nomeDoTipo) =>
        nomeDoTipo is null ? "de um resultado preliminar" : $"do resultado preliminar '{nomeDoTipo}'";

    private static string ResultadoCitado(string? nomeDoTipo) =>
        nomeDoTipo is null ? "um resultado" : $"o resultado '{nomeDoTipo}'";

    private string LugarDe(IdentidadeDoItemDoEdital item) => IdentidadeDoItemDoEdital.LugarGravadoNaChave(item.Chave) switch
    {
        ({ } faseId, _) when fasesDaBase.FirstOrDefault(fase => fase.FaseCanonicaOrigemId == faseId) is { } fase => LugarDaDeclaracao.DaFase(fase.Citacao),
        (_, { } etapaId) when etapasDaBase.FirstOrDefault(etapa => etapa.Id == etapaId) is { } etapa => LugarDaDeclaracao.DaEtapa(etapa.Nome, etapa.Ordem),
        _ => "na versão publicada",
    };
}

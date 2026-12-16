namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ConferenciaDoResultadoPorBanca
{
    internal static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao)
    {
        (FaseCronograma[] fases, EtapaProcesso[] etapas, HashSet<string> chaves) = BancaDaPublicacaoPrevista.DadosDoDocumento(configuracao);
        Lugar[] lugares = [.. Lugares(configuracao.Origem, fases, etapas)];
        Preliminar[] preliminares = [.. lugares.SelectMany(PreliminaresPorBanca)];
        return [.. preliminares.Where(static p => p.Produto.BancasQuePublicamChaves.Count == 0).Select(RecusaDoPreliminar),
            .. lugares.SelectMany(l => DefinitivosComConjuntoDiferente(l, preliminares.Where(p => p.Lugar == l), fases, etapas, chaves))];
    }

    private static IEnumerable<Lugar> Lugares(OrigemNoDocumento origem, FaseCronograma[] fases, EtapaProcesso[] etapas) =>
    [
        .. origem.NaOrdemDeOrigem("fases", fases.Length).Select(i => DaFase(fases[i], i, origem)).OfType<Lugar>(),
        .. origem.NaOrdemDeOrigem("etapas", etapas.Length).Select(i => DaEtapa(etapas[i], i, origem)).OfType<Lugar>(),
    ];

    private static Lugar? DaFase(FaseCronograma fase, int indice, OrigemNoDocumento origem)
    {
        IReadOnlySet<string> recusadas = origem.PartesRecusadasDe($"fases[{indice}]");
        if (recusadas.Contains(FaseDeclarada.ListaDosProdutos) || recusadas.Contains(FaseDeclarada.CampoDaRegraDeRecurso)) return null;
        Guid[] preliminaresIndicados = fase.RegraRecurso is { Parametros.FormaDeAbertura: FormaDeAberturaDoRecurso.ResultadoPorBanca } regra
            ? [regra.ProdutoAncoraId] : [];
        return new($"A fase {fase.Citacao}", [.. ProdutosPrevistosNoLugar.DaFase(fase, indice, origem)], preliminaresIndicados);
    }

    private static Lugar? DaEtapa(EtapaProcesso etapa, int indice, OrigemNoDocumento origem)
    {
        IReadOnlySet<string> recusadas = origem.PartesRecusadasDe($"etapas[{indice}]");
        if (recusadas.Contains(EtapaDeclarada.ListaDosProdutos) || recusadas.Contains(EtapaDeclarada.ListaDosRecursos)) return null;
        Guid[] preliminaresIndicados = [.. etapa.Recursos.Where(static r => r.Parametros.FormaDeAbertura == FormaDeAberturaDoRecurso.ResultadoPorBanca)
            .Select(static r => r.ProdutoAncoraId)];
        return new($"A etapa '{etapa.Nome}'", [.. ProdutosPrevistosNoLugar.DaEtapa(etapa, indice, origem)], preliminaresIndicados);
    }

    private static IEnumerable<Preliminar> PreliminaresPorBanca(Lugar lugar) =>
        lugar.Produtos.Where(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar && lugar.PreliminaresIndicados.Contains(p.Id))
            .Select(p => new Preliminar(lugar, p));

    private static IEnumerable<FieldError> DefinitivosComConjuntoDiferente(Lugar lugar, IEnumerable<Preliminar> indicados, FaseCronograma[] fases, EtapaProcesso[] etapas, HashSet<string> chaves)
    {
        Preliminar[] preliminares = [.. indicados.Where(static p => p.Produto.BancasQuePublicamChaves.Count > 0)];
        return lugar.Produtos.Where(p => p.BancasQuePublicamChaves.Count > 0 && preliminares.Any(
            preliminar => ConjuntosDiferentes(preliminar, p, fases, etapas, chaves))).Select(p => RecusaDoDefinitivo(lugar, p));
    }

    private static bool ConjuntosDiferentes(Preliminar preliminar, ProdutoPrevistoNoLugar definitivo, FaseCronograma[] fases, EtapaProcesso[] etapas, HashSet<string> chaves) =>
        PreliminaresDaMateria.DefinitivosQueFecham(fases, etapas, preliminar.Produto.Id).Contains(definitivo.Id)
        && ChavesExistem(preliminar.Produto, chaves) && ChavesExistem(definitivo, chaves)
        && !ConjuntoDasBancas(preliminar.Produto).SetEquals(ConjuntoDasBancas(definitivo));

    private static bool ChavesExistem(ProdutoPrevistoNoLugar produto, HashSet<string> chaves) =>
        produto.BancasQuePublicamChaves.All(chaves.Contains);

    private static HashSet<string> ConjuntoDasBancas(ProdutoPrevistoNoLugar produto) =>
        produto.BancasQuePublicamChaves.ToHashSet(StringComparer.Ordinal);

    private static FieldError RecusaDoPreliminar(Preliminar preliminar) => new($"{preliminar.Produto.Caminho}.bancasQuePublicamChaves",
        new DomainError(AberturaDoRecursoErrorCodes.PreliminarPorBancaSemBancasQuePublicam,
            $"{preliminar.Lugar.Citacao} abre o recurso pelo resultado de cada banca, mas o resultado preliminar indicado não informa as bancas que o publicam. Indique ao menos uma banca nele, ou troque a forma de abertura do recurso para resultado preliminar consolidado."));

    private static FieldError RecusaDoDefinitivo(Lugar lugar, ProdutoPrevistoNoLugar produto) => new($"{produto.Caminho}.bancasQuePublicamChaves",
        new DomainError(AberturaDoRecursoErrorCodes.DefinitivoComBancasDiferentesDoPreliminar,
            $"{lugar.Citacao} tem um resultado definitivo com bancas diferentes das do resultado preliminar em que o recurso se apoia. Indique as mesmas bancas do preliminar, em qualquer ordem, ou deixe a lista vazia para reunir todas."));

    private sealed record Lugar(string Citacao, ProdutoPrevistoNoLugar[] Produtos, Guid[] PreliminaresIndicados);
    private sealed record Preliminar(Lugar Lugar, ProdutoPrevistoNoLugar Produto);
}

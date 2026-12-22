namespace Unifesspa.UniPlus.Testes.Compartilhado;

using System.Collections.Concurrent;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

internal static class RegrasDoPreenchimentoDeTeste
{
    private static readonly ConcurrentDictionary<string, RegraCatalogo> Geradas = new(StringComparer.Ordinal);

    public static PreenchimentoDeclarado Ampla(RegraCatalogo ocupacao, RegraCatalogo quadro) =>
        new(new(RegraDoCatalogoCitada.De(ocupacao)), new(RegraDoCatalogoCitada.De(quadro)), Momento(), ["AC"], [new("AC", null)]);

    internal static PreenchimentoDeclarado Declarado(RegraDoCatalogoCitada ocupacao, RegraDoCatalogoCitada quadro)
    {
        (string?[] ordem, LinhaDeclarada[] linhas) = Itens(ocupacao.DeclaracaoDaRegra, quadro.DeclaracaoDaRegra);
        return new(new(ocupacao), new(quadro), Momento(), ordem, linhas);
    }

    internal static PreenchimentoDeclarado Federal() => Declarado(
        RegraFederal(RegraDeOcupacaoDasVagas.Lei12711.Codigo()),
        RegraFederal(RegraDoQuadroDeRemanejamento.Lei12711.Codigo()));

    internal static RegraCitada Momento() => new(RegraFederal(RegraDoMomentoDoRemanejamento.NaHora.Codigo()));

    private static RegraDoCatalogoCitada RegraFederal(string codigo) =>
        RegraDoCatalogoCitada.De(RegraCatalogoSeed.Itens.Single(regra => regra.Codigo == codigo && regra.Versao == "v1").ParaRegraDoCatalogo());

    internal static void DefinirAmpla(ProcessoSeletivo processo) =>
        processo.DefinirPreenchimentoDasVagas(Ampla(Ocupacao, Quadro)).IsSuccess.Should().BeTrue();

    internal static PreenchimentoDeclarado Personalizado(string[] codigos)
    {
        LinhaDeclarada[] linhas = [.. codigos.Select(static codigo => new LinhaDeclarada(codigo, null))];
        RegraCatalogo ocupacao = Gerar(TipoRegra.RegraOcupacaoVagas, JsonSerializer.Serialize(new { ordem_de_ocupacao = codigos }));
        RegraCatalogo quadro = Gerar(TipoRegra.RegraQuadroRemanejamento,
            JsonSerializer.Serialize(new { quadro_de_remanejamento = codigos.Select(static codigo => new { modalidade = codigo }) }));
        return new(new(RegraDoCatalogoCitada.De(ocupacao)), new(RegraDoCatalogoCitada.De(quadro)), Momento(), codigos, linhas);
    }

    internal static RegraCatalogo Gerada(RegraCitada regra) => Geradas[regra.Encontrada!.Referencia.Codigo];

    internal static PreenchimentoDeclarado DaSemente(int indice, IReadOnlyList<string?> ordem, IReadOnlyList<LinhaDeclarada?> linhas) =>
        new(new(RegraDoCatalogoCitada.De(RegraDaSemente(TipoRegra.RegraOcupacaoVagas, indice))),
            new(RegraDoCatalogoCitada.De(RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, indice))), Momento(), ordem, linhas);

    internal static (string?[] Ordem, LinhaDeclarada[] Linhas) Itens(JsonElement ocupacao, JsonElement quadro)
    {
        string?[] ordem = [.. DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(ocupacao)!];
        LinhaDeclarada[] linhas = Linhas(quadro);
        return (ordem, linhas);
    }

    internal static (string?[] Ordem, LinhaDeclarada[] Linhas) Itens(JsonElement quadro)
    {
        LinhaDeclarada[] linhas = Linhas(quadro);
        return ([.. linhas.Select(linha => linha.ModalidadeCodigo)], linhas);
    }

    private static LinhaDeclarada[] Linhas(JsonElement quadro) =>
        [.. DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(quadro)!.Select(linha =>
            new LinhaDeclarada(linha.ModalidadeCodigo, [.. linha.Destinos]))];

    internal static RegraCatalogo RegraDaSemente(TipoRegra tipo, int indice) =>
        RegraCatalogoSeed.Itens.Where(regra => regra.Tipo == tipo).ElementAt(indice).ParaRegraDoCatalogo();

    public static bool EhGerada(string codigo) => Geradas.ContainsKey(codigo);

    public static RegraCatalogo Gerar(TipoRegra tipo, string declaracao)
    {
        RegraCatalogo regra = Criar($"PREENCHIMENTO_TESTE_{Guid.NewGuid():N}", tipo, declaracao);
        Geradas[regra.Codigo] = regra;
        return regra;
    }

    public static RegraCatalogo Ocupacao { get; } = Criar("OCUPACAO_AC_DE_TESTE", TipoRegra.RegraOcupacaoVagas, """{"ordem_de_ocupacao":["AC"]}""");
    public static RegraCatalogo Quadro { get; } = Criar("QUADRO_AC_DE_TESTE", TipoRegra.RegraQuadroRemanejamento, """{"quadro_de_remanejamento":[{"modalidade":"AC"}]}""");

    public static RegraDoCatalogoCitada Citada(ReferenciaRegra referencia)
    {
        if (Geradas.TryGetValue(referencia.Codigo, out RegraCatalogo? gerada) && gerada.Versao == referencia.Versao)
            return new(gerada.Tipo, referencia, gerada.DeclaracaoDaRegra);
        RegraCatalogo? teste = new[] { Ocupacao, Quadro }.FirstOrDefault(regra => regra.Codigo == referencia.Codigo && regra.Versao == referencia.Versao);
        if (teste is not null) return new(teste.Tipo, referencia, teste.DeclaracaoDaRegra);
        RegraCatalogoSeedItem? federal = RegraCatalogoSeed.Itens.FirstOrDefault(regra => regra.Codigo == referencia.Codigo
            && regra.Versao == referencia.Versao && regra.Tipo is TipoRegra.RegraOcupacaoVagas or TipoRegra.RegraQuadroRemanejamento or TipoRegra.RegraMomentoRemanejamento);
        return federal is null ? new(default, referencia, default) : new(federal.Tipo, referencia, JsonSerializer.Deserialize<JsonElement>(federal.DeclaracaoDaRegraJson));
    }

    private static RegraCatalogo Criar(string codigo, TipoRegra tipo, string declaracao) =>
        RegraCatalogo.Criar(codigo, "v1", tipo, JsonSerializer.Deserialize<JsonElement>(declaracao), JsonSerializer.Deserialize<JsonElement>("[]"), "Regra de teste");
}

namespace Unifesspa.UniPlus.Testes.Compartilhado;

using System.Collections.Concurrent;
using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class RegrasDoPreenchimentoDeTeste
{
    private static readonly ConcurrentDictionary<string, RegraCatalogo> Geradas = new(StringComparer.Ordinal);

    public static bool EhGerada(string codigo) => Geradas.ContainsKey(codigo);

    public static RegraCatalogo Gerar(TipoRegra tipo, string declaracao)
    {
        RegraCatalogo regra = Criar($"PREENCHIMENTO_TESTE_{Guid.NewGuid():N}", tipo, declaracao);
        Geradas[regra.Codigo] = regra;
        return regra;
    }

    public static RegraCatalogo Ocupacao { get; } = Criar("OCUPACAO_AC_DE_TESTE", TipoRegra.RegraOcupacaoVagas, """{"ordem_de_ocupacao":["AC"]}""");
    public static RegraCatalogo Quadro { get; } = Criar("QUADRO_AC_DE_TESTE", TipoRegra.RegraQuadroRemanejamento, """{"quadro_de_remanejamento":[{"modalidade":"AC"}]}""");

    public static IReadOnlyList<(string Codigo, TipoRegra Tipo, string Declaracao)> Federais { get; } =
    [
        (RegraDeOcupacaoDasVagas.Lei12711.Codigo(), TipoRegra.RegraOcupacaoVagas, """{"ordem_de_ocupacao":["AC","LI_EP","LI_PCD","LI_Q","LI_PPI","LB_EP","LB_PCD","LB_Q","LB_PPI"]}"""),
        (RegraDeOcupacaoDasVagas.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), TipoRegra.RegraOcupacaoVagas, """{"ordem_de_ocupacao":["AC","AC_PCD","LI_EP","LI_PCD","LI_Q","LI_PPI","LB_EP","LB_PCD","LB_Q","LB_PPI"]}"""),
        (RegraDeOcupacaoDasVagas.ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), TipoRegra.RegraOcupacaoVagas, """{"ordem_de_ocupacao":["AC","AC_PCD"]}"""),
        (RegraDeOcupacaoDasVagas.PorAcrescimoIndigenaEQuilombola.Codigo(), TipoRegra.RegraOcupacaoVagas, """{"ordem_de_ocupacao":["AC_I","AC_Q"]}"""),
        (RegraDeOcupacaoDasVagas.NaOrdemDeclarada.Codigo(), TipoRegra.RegraOcupacaoVagas, """{"ordem_de_ocupacao":null}"""),
        (RegraDoQuadroDeRemanejamento.Lei12711.Codigo(), TipoRegra.RegraQuadroRemanejamento, """{"quadro_de_remanejamento":[{"modalidade":"AC"},{"modalidade":"LI_EP","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","AC"]},{"modalidade":"LI_PCD","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_EP","AC"]},{"modalidade":"LI_Q","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_PCD","LI_EP","AC"]},{"modalidade":"LI_PPI","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_EP","destinos":["LB_PPI","LB_Q","LB_PCD","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_PCD","destinos":["LB_PPI","LB_Q","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_Q","destinos":["LB_PPI","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_PPI","destinos":["LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]}]}"""),
        (RegraDoQuadroDeRemanejamento.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), TipoRegra.RegraQuadroRemanejamento, """{"quadro_de_remanejamento":[{"modalidade":"AC"},{"modalidade":"AC_PCD","destinos":["AC"]},{"modalidade":"LI_EP","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","AC"]},{"modalidade":"LI_PCD","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_EP","AC"]},{"modalidade":"LI_Q","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_PCD","LI_EP","AC"]},{"modalidade":"LI_PPI","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_EP","destinos":["LB_PPI","LB_Q","LB_PCD","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_PCD","destinos":["LB_PPI","LB_Q","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_Q","destinos":["LB_PPI","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_PPI","destinos":["LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]}]}"""),
        (RegraDoQuadroDeRemanejamento.ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), TipoRegra.RegraQuadroRemanejamento, """{"quadro_de_remanejamento":[{"modalidade":"AC"},{"modalidade":"AC_PCD","destinos":["AC"]}]}"""),
        (RegraDoQuadroDeRemanejamento.PorAcrescimoIndigenaEQuilombola.Codigo(), TipoRegra.RegraQuadroRemanejamento, """{"quadro_de_remanejamento":[{"modalidade":"AC_I","destinos":["AC_Q"]},{"modalidade":"AC_Q","destinos":["AC_I"]}]}"""),
        (RegraDoQuadroDeRemanejamento.DoCadastroDasModalidades.Codigo(), TipoRegra.RegraQuadroRemanejamento, """{"quadro_de_remanejamento":null}"""),
    ];

    public static RegraDoCatalogoCitada Citada(ReferenciaRegra referencia)
    {
        if (Geradas.TryGetValue(referencia.Codigo, out RegraCatalogo? gerada) && gerada.Versao == referencia.Versao)
            return new(gerada.Tipo, referencia, gerada.DeclaracaoDaRegra);
        RegraCatalogo? teste = new[] { Ocupacao, Quadro }.FirstOrDefault(regra => regra.Codigo == referencia.Codigo && regra.Versao == referencia.Versao);
        if (teste is not null) return new(teste.Tipo, referencia, teste.DeclaracaoDaRegra);
        (string Codigo, TipoRegra Tipo, string Declaracao) federal = Federais.FirstOrDefault(regra => regra.Codigo == referencia.Codigo && referencia.Versao == "v1");
        return federal.Codigo is null ? new(default, referencia, default) : new(federal.Tipo, referencia, JsonSerializer.Deserialize<JsonElement>(federal.Declaracao));
    }

    private static RegraCatalogo Criar(string codigo, TipoRegra tipo, string declaracao) =>
        RegraCatalogo.Criar(codigo, "v1", tipo, JsonSerializer.Deserialize<JsonElement>(declaracao), JsonSerializer.Deserialize<JsonElement>("[]"), "Regra de teste");
}

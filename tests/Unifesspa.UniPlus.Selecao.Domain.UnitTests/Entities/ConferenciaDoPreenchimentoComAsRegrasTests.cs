namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;
using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

public sealed class ConferenciaDoPreenchimentoComAsRegrasTests
{
    private const string Ordem = """{"ordem_de_ocupacao":["AC","AC_PCD"]}""";
    private const string Quadro = """{"quadro_de_remanejamento":[{"modalidade":"AC"},{"modalidade":"AC_PCD","destinos":["AC"]}]}""";
    private static RegraCatalogo Regra(TipoRegra tipo, string json) => RegraCatalogo.Criar("REGRA", "v1", tipo, JsonSerializer.Deserialize<JsonElement>(json), JsonSerializer.Deserialize<JsonElement>("[]"), "Base legal");
    private static RegraCatalogo Ocupacao(string json = Ordem) => Regra(TipoRegra.RegraOcupacaoVagas, json);
    private static RegraCatalogo QuadroRegra(string json = Quadro) => Regra(TipoRegra.RegraQuadroRemanejamento, json);
    private static PreenchimentoDasVagas CriarPreenchimento(ReferenciaRegra regra, IReadOnlyList<string?> ordem,
        IReadOnlyList<(string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)> linhas)
    {
        PreenchimentoDeclarado declarado = new(new RegraCitada(null), new RegraCitada(null), null, ordem,
            linhas.Select(linha => new LinhaDeclarada(linha.ModalidadeCodigo, linha.Destinos)).ToList());
        FormaDoPreenchimento forma = PreenchimentoDasVagas.ConferirForma(declarado);
        return PreenchimentoDasVagas.Criar(regra, regra, null, forma.Itens);
    }

    private static PreenchimentoDasVagas Preenchimento(string?[]? ordem = null, (string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)[]? linhas = null)
    {
        ReferenciaRegra referencia = ReferenciaRegra.De("REGRA", "v1", new string('a', 64));
        return CriarPreenchimento(referencia, ordem ?? ["AC", "AC_PCD"], linhas ?? [("AC", null), ("AC_PCD", new string?[] { "AC" })]);
    }

    [Fact]
    public void Conferir_RegrasAusentes_RecusaAmbas() => ConferenciaDoPreenchimentoComAsRegras.Conferir(Preenchimento(), null, null, false).Select(e => e.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada, PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada);

    [Fact]
    public void Conferir_TiposDiferentes_RecusaAmbas() => ConferenciaDoPreenchimentoComAsRegras.Conferir(Preenchimento(), QuadroRegra(), Ocupacao(), false).Select(e => e.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.RegraDeTipoDiferente, PreenchimentoDasVagasErrorCodes.RegraDeTipoDiferente);

    [Fact]
    public void Conferir_DadosDaSementeIguais_Aceita() => ConferenciaDoPreenchimentoComAsRegras.Conferir(Preenchimento(), DaSemente(TipoRegra.RegraOcupacaoVagas, Ordem), DaSemente(TipoRegra.RegraQuadroRemanejamento, Quadro), false).Should().BeEmpty();

    private static RegraCatalogo DaSemente(TipoRegra tipo, string json)
    {
        RegraCatalogoSeedItem item = RegraCatalogoSeed.Itens.Single(i => i.Tipo == tipo && i.DeclaracaoDaRegraJson == json);
        return RegraCatalogo.Criar(item.Codigo, item.Versao, item.Tipo, JsonSerializer.Deserialize<JsonElement>(item.DeclaracaoDaRegraJson), JsonSerializer.Deserialize<JsonElement>(item.InvariantesJson), item.BaseLegal);
    }

    [Fact]
    public void Conferir_OrdemDiferente_RecusaUmaVez() => ConferenciaDoPreenchimentoComAsRegras.Conferir(Preenchimento(["AC_PCD", "AC"]), Ocupacao(), QuadroRegra(), false).Select(e => e.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.OrdemDivergeDaRegra);

    [Fact]
    public void Conferir_LinhasDiferentes_RecusaCadaLinha() => ConferenciaDoPreenchimentoComAsRegras.Conferir(Preenchimento(linhas: [("AC", new string?[] { "AC_PCD" }), ("AC_PCD", null)]), Ocupacao(), QuadroRegra(), false).Select(e => e.Field).Should().Equal("quadroDeRemanejamento[0].destinos", "quadroDeRemanejamento[1].destinos");

    [Fact]
    public void Conferir_ModalidadeSemLinha_RecusaQuadro() => ConferenciaDoPreenchimentoComAsRegras.Conferir(Preenchimento(linhas: [("AC", null)]), Ocupacao(), QuadroRegra(), false).Select(e => e.Field).Should().Equal("quadroDeRemanejamento");

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 2)]
    public void Conferir_RegrasAbertas_DependeDaOferta(bool oferta, int quantidade)
    {
        IReadOnlyList<FieldError> erros = ConferenciaDoPreenchimentoComAsRegras.Conferir(Preenchimento(), Ocupacao("""{"ordem_de_ocupacao":null}"""), QuadroRegra("""{"quadro_de_remanejamento":null}"""), oferta);
        erros.Should().HaveCount(quantidade);
        erros.Should().OnlyContain(e => e.Error.Code == PreenchimentoDasVagasErrorCodes.RegraDeConjuntoAbertoSemOfertaAberta);
    }

    [Fact]
    public void Conferir_RecusasDeConferenciasCompativeis_MantemSequencia()
    {
        IReadOnlyList<FieldError> erros = ConferenciaDoPreenchimentoComAsRegras.Conferir(Preenchimento(["AC_PCD", "AC"]), Ocupacao(), null, false);
        erros.Select(e => (e.Error.Code, e.Field)).Should().Equal((PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada, "regraDoQuadroDeRemanejamento"), (PreenchimentoDasVagasErrorCodes.OrdemDivergeDaRegra, "ordemDeOcupacao"));
    }
    [Fact]
    public void Conferir_LinhaSemModalidadeNaRegra_RecusaLinha()
    {
        IReadOnlyList<FieldError> erros = ConferenciaDoPreenchimentoComAsRegras.Conferir(Preenchimento(linhas: [("AC", null), ("OUTRA", null)]), Ocupacao(), QuadroRegra(), false);
        erros.Select(e => e.Field).Should().Equal("quadroDeRemanejamento[1].destinos", "quadroDeRemanejamento");
    }

    [Fact]
    public void Conferir_OrdemDivergenteEQuadroAberto_AcumulaNaOrdem()
    {
        IReadOnlyList<FieldError> erros = ConferenciaDoPreenchimentoComAsRegras.Conferir(Preenchimento(["AC_PCD", "AC"]), Ocupacao(), QuadroRegra("""{"quadro_de_remanejamento":null}"""), false);
        erros.Select(e => (e.Error.Code, e.Field)).Should().Equal((PreenchimentoDasVagasErrorCodes.OrdemDivergeDaRegra, "ordemDeOcupacao"), (PreenchimentoDasVagasErrorCodes.RegraDeConjuntoAbertoSemOfertaAberta, "regraDoQuadroDeRemanejamento"));
    }
}

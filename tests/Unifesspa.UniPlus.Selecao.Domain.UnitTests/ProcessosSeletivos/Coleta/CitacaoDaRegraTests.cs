namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

/// <summary>Cada dado citado por uma condição é uma citação, com a alternativa e a posição dela, como o documento da configuração as escreve.</summary>
public sealed class CitacaoDaRegraTests
{
    private static CondicaoDnf Condicao(string dado) => CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(1)).Value!;

    private static PredicadoDnf Predicado(params (int Alternativa, string Dado)[] condicoes) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([.. condicoes.Select(static c => (c.Alternativa, Condicao(c.Dado)))]).Value!;

    [Fact(DisplayName = "A citação do predicado leva a alternativa e a posição da condição na alternativa")]
    public void DoPredicado_PosicaoPorAlternativaECondicao()
    {
        PredicadoDnf predicado = Predicado((0, "renda"), (0, "idade"), (1, "cota"));

        CitacaoDaRegra.DoPredicado(predicado, "exibicao").Should().Equal(
            new CitacaoDaRegra("renda", "exibicao[0][0].codigoDoDado"),
            new CitacaoDaRegra("idade", "exibicao[0][1].codigoDoDado"),
            new CitacaoDaRegra("cota", "exibicao[1][0].codigoDoDado"));
    }

    [Fact(DisplayName = "A condição da obrigatoriedade e a do grupo usam o campo que o chamador nomeia")]
    public void DoPredicado_UsaOPrefixoDado()
    {
        CitacaoDaRegra.DoPredicado(Predicado((0, "renda")), "obrigatoriedade.quando").Single().Posicao
            .Should().Be("obrigatoriedade.quando[0][0].codigoDoDado");
    }

    [Fact(DisplayName = "O mesmo dado citado em duas condições dá duas citações, cada uma na sua posição")]
    public void DoPredicado_DadoRepetido_UmaCitacaoPorCondicao()
    {
        CitacaoDaRegra.DoPredicado(Predicado((0, "renda"), (1, "renda")), "exibicao").Select(static c => c.Posicao)
            .Should().Equal("exibicao[0][0].codigoDoDado", "exibicao[1][0].codigoDoDado");
    }

    [Fact(DisplayName = "Sem condição, o predicado ausente não cita nada")]
    public void DoPredicado_Ausente_SemCitacoes()
    {
        CitacaoDaRegra.DoPredicado(null, "exibicao").Should().BeEmpty();
    }

    [Fact(DisplayName = "As opções permitidas citam pela restrição, pela entrada e pela condição dela")]
    public void DasRestricoes_OpcoesPermitidas_PosicaoDaEntrada()
    {
        OpcoesPermitidas permitidas = new(
            [new OpcoesCondicionadas(null, ["A"]), new OpcoesCondicionadas(Predicado((0, "uf")), ["B"])]);

        CitacaoDaRegra.DasRestricoes([new TamanhoTexto(1, 5), permitidas]).Should().Equal(
            new CitacaoDaRegra("uf", "restricoes[1].entradas[1].quando[0][0].codigoDoDado"));
    }

    [Fact(DisplayName = "As opções formadas pelas respostas e os municípios da UF citam os dados no campo da restrição")]
    public void DasRestricoes_DadosDaRestricao_PosicaoDaRestricao()
    {
        CitacaoDaRegra.DasRestricoes([new OpcoesDasRespostas(["curso_1", "curso_2"]), new MunicipiosDaUf("uf")]).Should().Equal(
            new CitacaoDaRegra("curso_1", "restricoes[0].codigosDosDados"),
            new CitacaoDaRegra("curso_2", "restricoes[0].codigosDosDados"),
            new CitacaoDaRegra("uf", "restricoes[1].codigosDosDados"));
    }
}

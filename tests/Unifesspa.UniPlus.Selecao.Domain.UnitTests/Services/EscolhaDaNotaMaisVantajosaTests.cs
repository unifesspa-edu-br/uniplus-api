namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class EscolhaDaNotaMaisVantajosaTests
{
    private static NotaEmComparacao Nota(decimal valor, params (string Area, decimal Valor)[] areas) =>
        new(valor, areas.ToDictionary(static area => area.Area, static area => area.Valor));

    [Fact]
    public void Escolher_SemNotas_LancaExcecao()
    {
        Action acao = () => EscolhaDaNotaMaisVantajosa.Escolher([], []);
        acao.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Escolher_ComUmaNota_RetornaSuaPosicao()
    {
        ResultadoDaEscolhaDaNota resultado = EscolhaDaNotaMaisVantajosa.Escolher([Nota(1)], []);
        resultado.Decisao.Should().Be(MotivoDaIndicacaoDaNota.SoUmaNota);
        resultado.Restantes.Should().Equal(0);
        resultado.AreaQueDecidiu.Should().BeNull();
    }

    [Fact]
    public void Escolher_ComMaiorNotaUnica_RetornaSuaPosicao()
    {
        ResultadoDaEscolhaDaNota resultado = EscolhaDaNotaMaisVantajosa.Escolher([Nota(1), Nota(3), Nota(2)], []);
        resultado.Decisao.Should().Be(MotivoDaIndicacaoDaNota.MaiorNota);
        resultado.Restantes.Should().Equal(1);
        resultado.AreaQueDecidiu.Should().BeNull();
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    [InlineData("C")]
    public void Escolher_ComAreaQueDecide_RetornaAreaEIndice(string area)
    {
        NotaEmComparacao[] notas = [Nota(5), Nota(9), Nota(9, (area, 0)), Nota(2)];
        ResultadoDaEscolhaDaNota resultado = EscolhaDaNotaMaisVantajosa.Escolher(notas, ["A", "B", "C"]);
        resultado.Decisao.Should().Be(MotivoDaIndicacaoDaNota.DesempatePorArea);
        resultado.Restantes.Should().Equal(2);
        resultado.AreaQueDecidiu.Should().Be(area);
    }

    [Fact]
    public void Escolher_ComEmpateTotal_RetornaTodosOsIndicesEmpatados()
    {
        NotaEmComparacao[] notas = [Nota(1), Nota(8, ("A", 3)), Nota(8, ("A", 3)), Nota(2)];
        ResultadoDaEscolhaDaNota resultado = EscolhaDaNotaMaisVantajosa.Escolher(notas, ["A", "B"]);
        resultado.Decisao.Should().Be(MotivoDaIndicacaoDaNota.Empate);
        resultado.Restantes.Should().Equal(1, 2);
        resultado.AreaQueDecidiu.Should().BeNull();
    }

    [Fact]
    public void Escolher_ComMilPermutacoes_MantemAsNotasEscolhidas()
    {
        NotaEmComparacao[] notas = [Nota(9, ("A", 4)), Nota(9, ("A", 4)), Nota(9, ("A", 2)), Nota(3)];
        Random aleatorio = new(731);
        for (int tentativa = 0; tentativa < 1000; tentativa++)
        {
            NotaEmComparacao[] permutadas = [.. notas.OrderBy(_ => aleatorio.Next())];
            ResultadoDaEscolhaDaNota resultado = EscolhaDaNotaMaisVantajosa.Escolher(permutadas, ["A"]);
            resultado.Decisao.Should().Be(MotivoDaIndicacaoDaNota.Empate);
            resultado.Restantes.Select(indice => permutadas[indice]).Should().BeEquivalentTo(notas.Take(2));
        }
    }
    [Theory]
    [InlineData(0, "A")]
    [InlineData(1, "B")]
    [InlineData(2, "C")]
    public void Escolher_ComAreasPresentes_RetornaPrimeiraAreaQueDecide(int posicao, string area)
    {
        decimal[] valores = [3m, 3m, 3m];
        valores[posicao] = 4m;
        NotaEmComparacao[] notas =
        [
            Nota(9, ("A", 3), ("B", 3), ("C", 3)),
            Nota(9, ("A", valores[0]), ("B", valores[1]), ("C", valores[2])),
        ];
        ResultadoDaEscolhaDaNota resultado = EscolhaDaNotaMaisVantajosa.Escolher(notas, ["A", "B", "C"]);
        resultado.Decisao.Should().Be(MotivoDaIndicacaoDaNota.DesempatePorArea);
        resultado.Restantes.Should().Equal(1);
        resultado.AreaQueDecidiu.Should().Be(area);
    }

    [Fact]
    public void Escolher_ComTresCandidatos_ReduzEmpatadosAntesDaDecisao()
    {
        NotaEmComparacao[] notas =
        [
            Nota(9, ("A", 5), ("B", 2)),
            Nota(9, ("A", 4), ("B", 9)),
            Nota(9, ("A", 5), ("B", 3)),
        ];
        ResultadoDaEscolhaDaNota resultado = EscolhaDaNotaMaisVantajosa.Escolher(notas, ["A", "B"]);
        resultado.Decisao.Should().Be(MotivoDaIndicacaoDaNota.DesempatePorArea);
        resultado.Restantes.Should().Equal(2);
        resultado.AreaQueDecidiu.Should().Be("B");
    }

    [Fact]
    public void Escolher_ComAreaAusenteENotaNegativa_PrefereNotaPresente()
    {
        ResultadoDaEscolhaDaNota resultado = EscolhaDaNotaMaisVantajosa.Escolher(
            [Nota(9), Nota(9, ("A", -1))], ["A"]);
        resultado.Decisao.Should().Be(MotivoDaIndicacaoDaNota.DesempatePorArea);
        resultado.Restantes.Should().Equal(1);
        resultado.AreaQueDecidiu.Should().Be("A");
    }
}

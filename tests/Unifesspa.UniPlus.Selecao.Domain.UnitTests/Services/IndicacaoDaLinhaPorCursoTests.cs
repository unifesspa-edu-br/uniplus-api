namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class IndicacaoDaLinhaPorCursoTests
{
    [Fact]
    public void Indicar_SomenteNoEmpate_InformaLinhasEmpatadas()
    {
        IndicacaoDaLinhaPorCurso.Indicar([Linha(8, 9), Linha(3, 9)], []).NumerosDasLinhasEmpatadas.Should().Equal(8, 3);
        IndicacaoDaLinhaPorCurso.Indicar([Linha(8, 9), Linha(3, 8)], []).NumerosDasLinhasEmpatadas.Should().BeEmpty();
        IndicacaoDaLinhaPorCurso.Indicar([], []).NumerosDasLinhasEmpatadas.Should().BeEmpty();
        IndicacaoDaLinhaPorCurso.Indicar([Linha(8, 9, 2), Linha(3, 9, 3)], ["A"]).NumerosDasLinhasEmpatadas.Should().BeEmpty();
        IndicacaoDaLinhaPorCurso.Indicar([Linha(8, 9), Linha(3, 9) with { TemNotas = false }], []).NumerosDasLinhasEmpatadas.Should().BeEmpty();
    }

    private static LinhaComValorNoCurso Linha(int numero, decimal nota, decimal area = 0) =>
        new(numero, nota, new Dictionary<string, decimal> { ["A"] = area });

    [Fact]
    public void Indicar_ZeroObtidoEOutraLinhaAusente_IndicaNotaObtida()
    {
        LinhaComValorNoCurso ausente = Linha(3, 0) with { TemNotas = false };
        IndicacaoNoCurso resultado = IndicacaoDaLinhaPorCurso.Indicar([ausente, Linha(8, 0)], []);
        resultado.NumeroDaLinhaIndicada.Should().Be(8);
        resultado.Motivo.Should().Be(MotivoDaIndicacaoDaNota.SoUmaNota);
    }

    [Fact]
    public void Indicar_DuasLinhasAusentes_MantemEmpate()
    {
        IndicacaoNoCurso resultado = IndicacaoDaLinhaPorCurso.Indicar(
            [Linha(3, 0) with { TemNotas = false }, Linha(8, 0) with { TemNotas = false }], []);
        resultado.Motivo.Should().Be(MotivoDaIndicacaoDaNota.Empate);
        resultado.NumeroDaLinhaIndicada.Should().BeNull();
    }

    [Fact]
    public void Indicar_UmaLinha_IndicaSuaNota()
    {
        IndicacaoNoCurso resultado = IndicacaoDaLinhaPorCurso.Indicar([Linha(7, 10)], []);
        resultado.NumeroDaLinhaIndicada.Should().Be(7);
        resultado.Motivo.Should().Be(MotivoDaIndicacaoDaNota.SoUmaNota);
        resultado.AreaQueDecidiu.Should().BeNull();
    }

    [Fact]
    public void Indicar_MaiorNota_IndicaLinhaCorrespondente()
    {
        IndicacaoNoCurso resultado = IndicacaoDaLinhaPorCurso.Indicar([Linha(8, 4), Linha(3, 9)], []);
        resultado.NumeroDaLinhaIndicada.Should().Be(3);
        resultado.Motivo.Should().Be(MotivoDaIndicacaoDaNota.MaiorNota);
        resultado.AreaQueDecidiu.Should().BeNull();
    }

    [Fact]
    public void Indicar_DesempatePorArea_IndicaLinhaEArea()
    {
        IndicacaoNoCurso resultado = IndicacaoDaLinhaPorCurso.Indicar([Linha(8, 9, 2), Linha(3, 9, 3)], ["A"]);
        resultado.NumeroDaLinhaIndicada.Should().Be(3);
        resultado.Motivo.Should().Be(MotivoDaIndicacaoDaNota.DesempatePorArea);
        resultado.AreaQueDecidiu.Should().Be("A");
    }

    [Fact]
    public void Indicar_Empate_NaoIndicaLinha()
    {
        IndicacaoNoCurso resultado = IndicacaoDaLinhaPorCurso.Indicar([Linha(8, 9, 3), Linha(3, 9, 3)], ["A"]);
        resultado.NumeroDaLinhaIndicada.Should().BeNull();
        resultado.Motivo.Should().Be(MotivoDaIndicacaoDaNota.Empate);
        resultado.AreaQueDecidiu.Should().BeNull();
    }

    [Fact]
    public void Indicar_SemLinhas_InformaQueNenhumaConcorre()
    {
        IndicacaoNoCurso resultado = IndicacaoDaLinhaPorCurso.Indicar([], []);
        resultado.NumeroDaLinhaIndicada.Should().BeNull();
        resultado.Motivo.Should().Be(MotivoDaIndicacaoDaNota.NenhumaLinhaConcorre);
        resultado.AreaQueDecidiu.Should().BeNull();
    }

    [Fact]
    public void Indicar_OrdemAlterada_MantemLinhaIndicada()
    {
        LinhaComValorNoCurso[] linhas = [Linha(8, 9, 2), Linha(3, 9, 3), Linha(6, 8, 4)];
        int? indicada = IndicacaoDaLinhaPorCurso.Indicar(linhas, ["A"]).NumeroDaLinhaIndicada;
        indicada.Should().Be(3);
        IndicacaoDaLinhaPorCurso.Indicar([linhas[2], linhas[1], linhas[0]], ["A"]).NumeroDaLinhaIndicada.Should().Be(indicada);
    }

    [Fact]
    public void Indicar_NumerosTrocados_MantemEscolhaPelaNota()
    {
        IndicacaoDaLinhaPorCurso.Indicar([Linha(1, 9), Linha(99, 8)], []).NumeroDaLinhaIndicada.Should().Be(1);
        IndicacaoDaLinhaPorCurso.Indicar([Linha(99, 9), Linha(1, 8)], []).NumeroDaLinhaIndicada.Should().Be(99);
        IndicacaoDaLinhaPorCurso.Indicar([Linha(1, 9), Linha(99, 9)], []).NumeroDaLinhaIndicada.Should().BeNull();
    }

    [Theory]
    [InlineData(MotivoDaIndicacaoDaNota.SoUmaNota, "SO_UMA_NOTA", "Só uma nota")]
    [InlineData(MotivoDaIndicacaoDaNota.MaiorNota, "MAIOR_NOTA", "Maior nota")]
    [InlineData(MotivoDaIndicacaoDaNota.DesempatePorArea, "DESEMPATE_POR_AREA", "Desempate por área")]
    [InlineData(MotivoDaIndicacaoDaNota.Empate, "EMPATE", "Empate")]
    [InlineData(MotivoDaIndicacaoDaNota.NenhumaLinhaConcorre, "NENHUMA_LINHA_CONCORRE", "Nenhuma linha concorre neste curso")]
    public void Catalogo_Motivo_RetornaCodigoERotulo(MotivoDaIndicacaoDaNota motivo, string codigo, string rotulo)
    {
        CatalogoDe<MotivoDaIndicacaoDaNota>.Obter(codigo).Should().Be(motivo);
        motivo.Codigo().Should().Be(codigo);
        motivo.Rotulo().Should().Be(rotulo);
    }
}

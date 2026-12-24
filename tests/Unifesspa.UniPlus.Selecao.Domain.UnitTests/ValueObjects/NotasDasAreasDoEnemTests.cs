namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class NotasDasAreasDoEnemTests
{
    [Fact(DisplayName = "Cada área guarda a sua nota e a sua presença, em qualquer ordem de chegada")]
    public void De_CincoAreasForaDeOrdem_GuardaCadaUmaNoSeuLugar()
    {
        NotasDasAreasDoEnem notas = NotasDasAreasDoEnem.De([.. Areas().Reverse()]);

        (notas.Redacao, notas.CienciasDaNatureza, notas.CienciasHumanas, notas.Linguagens, notas.Matematica)
            .Should().Be((0m, 501.123m, 502m, 503m, 1000m));
        (notas.SituacaoDaRedacao, notas.SituacaoDeCienciasDaNatureza, notas.SituacaoDeCienciasHumanas, notas.SituacaoDeLinguagens, notas.SituacaoDeMatematica)
            .Should().Be((SituacaoDaProvaNoEnem.Ausente, SituacaoDaProvaNoEnem.Presente, SituacaoDaProvaNoEnem.Presente, SituacaoDaProvaNoEnem.Presente, SituacaoDaProvaNoEnem.Presente));
    }

    [Fact(DisplayName = "Área que falta, que se repete ou que não é do ENEM é recusada")]
    public void De_AreasErradas_Recusa()
    {
        AreaDaAvaliacao[] areas = Areas();

        Recusar([.. areas.Take(4)]);
        Recusar([.. areas.Take(4), areas[0]]);
        Recusar([.. areas, areas[0]]);
        Recusar([.. areas.Take(4), areas[4] with { AreaCodigo = "FISICA" }]);
    }

    [Theory(DisplayName = "Nota fora da escala ou com mais casas do que a coluna guarda é recusada, sem arredondar e sem a nota na mensagem")]
    [InlineData("-0.001")]
    [InlineData("1000.001")]
    [InlineData("512.3456")]
    public void De_NotaQueAColunaNaoGuarda_Recusa(string nota)
    {
        AreaDaAvaliacao[] areas = Areas();
        areas[2] = areas[2] with { Nota = decimal.Parse(nota, System.Globalization.CultureInfo.InvariantCulture) };

        Recusar(areas).Message.Should().NotContain(nota);
    }

    [Fact(DisplayName = "Zeros à direita depois da terceira casa não mudam a nota e são aceitos")]
    public void De_ZerosADireita_Aceita()
    {
        AreaDaAvaliacao[] areas = Areas();
        areas[1] = areas[1] with { Nota = 501.12300m };

        NotasDasAreasDoEnem.De(areas).Should().Be(NotasDasAreasDoEnem.De(Areas()));
    }

    [Fact(DisplayName = "As cinco áreas saem na ordem padrão, cada uma com a sua nota e a sua presença")]
    public void PorArea_NaOrdemPadrao()
    {
        IReadOnlyList<AreaDaAvaliacao> porArea = NotasDasAreasDoEnem.De([.. Areas().Reverse()]).PorArea();

        porArea.Select(static area => area.AreaCodigo).Should().Equal(AreaDoEnem.Todas);
        porArea.Should().BeEquivalentTo(Areas());
    }

    [Fact(DisplayName = "A representação em texto não mostra nota")]
    public void ToString_NaoMostraNota() => NotasDasAreasDoEnem.De(Areas()).ToString().Should().Be("NotasDasAreasDoEnem");

    private static ArgumentException Recusar(AreaDaAvaliacao[] areas) =>
        FluentActions.Invoking(() => NotasDasAreasDoEnem.De(areas)).Should().Throw<ArgumentException>().Which;

    private static AreaDaAvaliacao[] Areas() =>
    [
        new(AreaDoEnem.Redacao, 0m, SituacaoDaProvaNoEnem.Ausente),
        new(AreaDoEnem.CienciasDaNatureza, 501.123m, SituacaoDaProvaNoEnem.Presente),
        new(AreaDoEnem.CienciasHumanas, 502m, SituacaoDaProvaNoEnem.Presente),
        new(AreaDoEnem.Linguagens, 503m, SituacaoDaProvaNoEnem.Presente),
        new(AreaDoEnem.Matematica, 1000m, SituacaoDaProvaNoEnem.Presente),
    ];
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class NotaCorrigidaPorRecursoTests
{
    [Theory]
    [InlineData(701, SituacaoDaProvaNoEnem.Presente, 700, SituacaoDaProvaNoEnem.Presente, 1)]
    [InlineData(700, SituacaoDaProvaNoEnem.Presente, 700, SituacaoDaProvaNoEnem.Presente, 0)]
    [InlineData(0, SituacaoDaProvaNoEnem.Presente, 0, SituacaoDaProvaNoEnem.Ausente, 1)]
    [InlineData(699, SituacaoDaProvaNoEnem.Presente, 700, SituacaoDaProvaNoEnem.Presente, -1)]
    public void Ordem_ComparaANotaENoEmpateQuemFezAProva(
        int nota, SituacaoDaProvaNoEnem situacao, int outraNota, SituacaoDaProvaNoEnem outraSituacao, int esperado) =>
        Math.Sign(OrdemDaNotaDaArea.De(new(AreaDoEnem.Redacao, nota, situacao))
            .CompareTo(OrdemDaNotaDaArea.De(new(AreaDoEnem.Redacao, outraNota, outraSituacao)))).Should().Be(esperado);

    [Fact(DisplayName = "O texto da nota corrigida não mostra a área, a nota nem a situação da prova")]
    public void NotaCorrigida_EmTexto_NaoMostraANota()
    {
        NotaCorrigidaPorRecurso corrigida = new(Guid.CreateVersion7(), EdicaoDoEnemDaNota.De("2025"),
            new(AreaDoEnem.Matematica, 731.5m, SituacaoDaProvaNoEnem.Presente), Guid.CreateVersion7());

        corrigida.ToString().Should().Contain(corrigida.DecisaoId.ToString())
            .And.NotContain("731").And.NotContain(AreaDoEnem.Matematica).And.NotContain("Presente");
    }
}

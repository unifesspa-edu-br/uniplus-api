namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class FormulariosDasRespostasTests
{
    [Fact]
    public void Equals_RetiradosComMesmoConteudo_ConsideraIguaisIndependentementeDaOrdem()
    {
        FormulariosDasRespostas primeiro = FormulariosDasRespostas.Reidratar([], [], [], ["A", "B"]);
        FormulariosDasRespostas outro = FormulariosDasRespostas.Reidratar([], [], [], ["B", "A"]);
        primeiro.Should().Be(outro);
        primeiro.GetHashCode().Should().Be(outro.GetHashCode());
    }

    [Fact]
    public void Equals_RetiradosDiferentes_ConsideraDiferentes()
    {
        FormulariosDasRespostas primeiro = FormulariosDasRespostas.Reidratar([], [], [], ["A"]);
        FormulariosDasRespostas outro = FormulariosDasRespostas.Reidratar([], [], [], ["B"]);
        primeiro.Should().NotBe(outro);
    }
}

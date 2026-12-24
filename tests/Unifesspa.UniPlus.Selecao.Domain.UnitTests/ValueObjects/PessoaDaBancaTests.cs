namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PessoaDaBancaTests
{
    [Fact]
    public void ToString_NaoMostraContaNemNome() =>
        new PessoaDaBanca("emissor", "conta", "Nome da Pessoa").ToString().Should().Be(nameof(PessoaDaBanca));
}

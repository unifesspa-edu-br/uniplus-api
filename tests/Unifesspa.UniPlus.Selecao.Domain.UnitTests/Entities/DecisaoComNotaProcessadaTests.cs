namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class DecisaoComNotaProcessadaTests
{
    [Fact]
    public void Registrar_DecisaoInformada_GuardaIdentificador()
    {
        Guid decisaoId = Guid.CreateVersion7();
        DecisaoComNotaProcessada registro = DecisaoComNotaProcessada.Registrar(decisaoId);

        registro.DecisaoId.Should().Be(decisaoId);
    }

    [Fact]
    public void Registrar_DecisaoVazia_Recusa()
    {
        Action registrar = () => DecisaoComNotaProcessada.Registrar(Guid.Empty);

        registrar.Should().Throw<ArgumentOutOfRangeException>();
    }
}

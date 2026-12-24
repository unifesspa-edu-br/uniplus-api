namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TextoSensivelCifradoTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(10801)]
    public void Reidratar_ComTamanhoForaDoIntervalo_Recusa(int tamanho)
    {
        Action reidratar = () => TextoSensivelCifrado.Reidratar(new byte[tamanho]);
        reidratar.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10800)]
    public void Reidratar_ComTamanhoNoLimite_Aceita(int tamanho)
    {
        TextoSensivelCifrado.Reidratar(new byte[tamanho]).ParaBytes().Should().HaveCount(tamanho);
    }

    [Fact]
    public void Reidratar_ComEntradaAlterada_PreservaConteudo()
    {
        byte[] entrada = [1, 2];
        TextoSensivelCifrado texto = TextoSensivelCifrado.Reidratar(entrada);
        entrada[0] = 3;
        texto.ParaBytes().Should().Equal(1, 2);
    }

    [Fact]
    public void ParaBytes_ComSaidaAlterada_PreservaConteudo()
    {
        TextoSensivelCifrado texto = TextoSensivelCifrado.Reidratar([1, 2]);
        byte[] saida = texto.ParaBytes();
        saida[0] = 3;
        texto.ParaBytes().Should().Equal(1, 2);
    }

    [Fact]
    public void ToString_ComConteudo_NaoRevelaConteudo()
    {
        TextoSensivelCifrado.Reidratar([1, 2]).ToString().Should().Be(nameof(TextoSensivelCifrado));
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LinkDaSalaCifradoTests
{
    private const int BytesDaCifra = 28;
    private const string PrefixoDaCifra = "vault:v1:";

    [Theory]
    [InlineData(0)]
    [InlineData(LinkDaSalaCifrado.TamanhoMaximoEmBytes + 1)]
    public void Reidratar_TamanhoForaDoIntervalo_Lanca(int tamanho)
    {
        Action reidratar = () => LinkDaSalaCifrado.Reidratar(new byte[tamanho]);
        reidratar.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(LinkDaSalaCifrado.TamanhoMaximoEmBytes)]
    public void Reidratar_TamanhoNoLimite_Aceita(int tamanho) =>
        LinkDaSalaCifrado.Reidratar(new byte[tamanho]).ParaBytes().Should().HaveCount(tamanho);

    [Fact]
    public void TamanhoMaximo_ComportaOMaiorLinkComCaracteresDeTresBytes()
    {
        const string inicio = "https://salas.exemplo.test/";
        LinkDaSala link = LinkDaSala.Ler(inicio + new string('€', LinkDaSala.TamanhoMaximoEmCaracteres - inicio.Length))!;
        string cifrado = PrefixoDaCifra + Convert.ToBase64String(new byte[link.ParaBytes().Length + BytesDaCifra]);
        Encoding.UTF8.GetByteCount(cifrado).Should().BeLessThanOrEqualTo(LinkDaSalaCifrado.TamanhoMaximoEmBytes);
    }

    [Fact]
    public void ParaBytes_EntradaESaidaAlteradas_PreservaOConteudo()
    {
        byte[] entrada = [1, 2];
        LinkDaSalaCifrado link = LinkDaSalaCifrado.Reidratar(entrada);
        entrada[0] = 3;
        link.ParaBytes()[1] = 3;
        link.ParaBytes().Should().Equal(1, 2);
    }

    [Fact]
    public void ToString_NaoMostraOConteudo() =>
        LinkDaSalaCifrado.Reidratar([1, 2]).ToString().Should().Be(nameof(LinkDaSalaCifrado));
}

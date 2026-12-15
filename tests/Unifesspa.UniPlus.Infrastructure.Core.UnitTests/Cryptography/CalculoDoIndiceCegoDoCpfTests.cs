namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cryptography;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

public sealed class CalculoDoIndiceCegoDoCpfTests
{
    private const string Cpf = "52998224725";

    [Fact]
    public async Task ComputarAsync_CpfNormalizado_UsaAChaveInformadaEOTextoComPrefixo()
    {
        IUniPlusBlindIndexService servico = Substitute.For<IUniPlusBlindIndexService>();
        byte[] indice = [1, 2, 3];
        byte[]? textoRecebido = null;
        servico.ComputarAsync("uniplus-modulo-a-hmac", Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>())
            .Returns(chamada =>
            {
                textoRecebido = chamada.ArgAt<ReadOnlyMemory<byte>>(1).ToArray();
                return indice;
            });

        byte[] resultado = await CalculoDoIndiceCegoDoCpf.ComputarAsync(servico, "uniplus-modulo-a-hmac", Cpf);

        textoRecebido.Should().Equal(Encoding.UTF8.GetBytes("cpf:" + Cpf));
        resultado.Should().Equal(indice);
    }

    [Fact]
    public async Task ComputarAsync_MesmoCpfEChavesDiferentes_ProduzIndicesDiferentes()
    {
        FakeUniPlusBlindIndexService servico = new();

        byte[] doModuloA = await CalculoDoIndiceCegoDoCpf.ComputarAsync(servico, "uniplus-modulo-a-hmac", Cpf);
        byte[] doModuloB = await CalculoDoIndiceCegoDoCpf.ComputarAsync(servico, "uniplus-modulo-b-hmac", Cpf);

        doModuloA.Should().NotEqual(doModuloB);
    }

    [Fact]
    public async Task ComputarAsync_NomeDaChaveVazio_Recusa()
    {
        Func<Task> calcular = async () => await CalculoDoIndiceCegoDoCpf.ComputarAsync(new FakeUniPlusBlindIndexService(), string.Empty, Cpf);

        await calcular.Should().ThrowAsync<ArgumentException>();
    }
}

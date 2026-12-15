namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

public sealed class PedidoDeEmailTests
{
    private readonly IUniPlusEncryptionService _cifra = new LocalAesEncryptionService(
        Options.Create(new EncryptionOptions { LocalKey = Convert.ToBase64String(new byte[32]) }),
        NullLogger<LocalAesEncryptionService>.Instance);

    [Fact]
    public async Task LerConteudoAsync_ConteudoOriginal_DevolveMensagem()
    {
        EnviarEmail email = Mensagem();
        PedidoDeEmail pedido = await PedidoDeEmail.CriarAsync(email, _cifra, DateTimeOffset.UtcNow, default);
        EnviarEmail obtido = await pedido.LerConteudoAsync(_cifra);
        obtido.Equals(email).Should().BeTrue("o conteúdo original deve ser preservado");
    }

    [Fact]
    public async Task CriarAsync_FinalidadeForaDoCatalogo_Recusa()
    {
        EnviarEmail email = Mensagem() with { Finalidade = "texto.livre" };
        Func<Task> acao = () => PedidoDeEmail.CriarAsync(email, _cifra, DateTimeOffset.UtcNow, default);
        await acao.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task CriarAsync_ConteudoPessoal_NaoGravaTextoClaro()
    {
        PedidoDeEmail pedido = await PedidoDeEmail.CriarAsync(Mensagem(), _cifra, DateTimeOffset.UtcNow, default);
        (!Encoding.UTF8.GetString(pedido.ConteudoCifrado!).Contains("helena@example.org")).Should().BeTrue("o endereço não deve aparecer em claro");
        (!Encoding.UTF8.GetString(pedido.ConteudoCifrado!).Contains("Helena Bianca Sueli Rezende")).Should().BeTrue("o nome não deve aparecer em claro");
    }

    [Fact]
    public async Task LerConteudoAsync_ConteudoDeOutroPedido_Recusa()
    {
        PedidoDeEmail primeiro = await PedidoDeEmail.CriarAsync(Mensagem(), _cifra, DateTimeOffset.UtcNow, default);
        PedidoDeEmail segundo = await PedidoDeEmail.CriarAsync(Mensagem(), _cifra, DateTimeOffset.UtcNow, default);
        primeiro.ConteudoCifrado = segundo.ConteudoCifrado;
        Func<Task> leitura = async () => await primeiro.LerConteudoAsync(_cifra);
        await leitura.Should().ThrowAsync<VinculoDoPedidoDeEmailInvalidoException>();
    }

    [Fact]
    public async Task CriarAsync_FalhaDaCifra_NaoCriaPedido()
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns<Task<byte[]>>(_ => throw new InvalidOperationException());
        Func<Task> criar = async () => await PedidoDeEmail.CriarAsync(Mensagem(), cifra, DateTimeOffset.UtcNow, default);
        await criar.Should().ThrowAsync<FalhaNaCifraDoPedidoDeEmailException>();
    }

    private static EnviarEmail Mensagem() => new(Guid.NewGuid(), "helena@example.org", "Aviso", "Helena Bianca Sueli Rezende", "<p>Olá</p>", "perfil.perfil_suspenso");
}

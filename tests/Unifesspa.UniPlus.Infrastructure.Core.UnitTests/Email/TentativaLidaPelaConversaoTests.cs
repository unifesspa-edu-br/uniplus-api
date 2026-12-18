namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

using Wolverine;

public sealed class TentativaLidaPelaConversaoTests
{
    [Fact]
    public void Obter_Repeticao_PreservaPrimeiraTentativa()
    {
        Envelope entrega = new() { Attempts = 1 };
        TentativaLidaPelaConversao.Obter(entrega).Should().Be(1);
        entrega.Headers.Should().ContainKey("uniplus-tentativa-lida");
        entrega.Attempts = 2;
        TentativaLidaPelaConversao.Obter(entrega).Should().Be(1);
    }

    [Fact]
    public async Task Handle_MensagemRetornada_NaoTransfereCabecalho()
    {
        Envelope recebida = new() { Attempts = 1 };
        PedidoDeEmailDoFormatoAntigo mensagem = new(Guid.NewGuid(), "teste@exemplo.test", "Teste", "Teste", "Teste", "instalacao.codigo");
        IRegistroDePedidosDeEmail registro = Substitute.For<IRegistroDePedidosDeEmail>();
        registro.RegistrarAsync(Arg.Any<IReadOnlyList<EnviarEmail>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<EntregarEmail>>([new(mensagem.MensagemId, mensagem.Finalidade)]));
        ConversaoDoPedidoAntigoDeEmail tratador = new(registro, Substitute.For<IRegistroDeAceiteIncertoDeEmail>(), NullLogger<ConversaoDoPedidoAntigoDeEmail>.Instance);
        IReadOnlyList<EntregarEmail> resultado = await tratador.Handle(mensagem, recebida, default);
        Envelope saida = new(resultado.Should().ContainSingle().Subject);
        recebida.Headers.Should().ContainKey("uniplus-tentativa-lida");
        saida.Headers.Should().NotContainKey("uniplus-tentativa-lida");
    }

    [Fact]
    public void Obter_PrimeiraExecucaoComTentativaAnterior_DevolveDois()
    {
        Envelope entrega = new() { Attempts = 2 };
        TentativaLidaPelaConversao.Obter(entrega).Should().Be(2);
    }
}

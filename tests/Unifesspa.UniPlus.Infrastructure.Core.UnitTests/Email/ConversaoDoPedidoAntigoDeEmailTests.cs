namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

public sealed class ConversaoDoPedidoAntigoDeEmailTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(7, true)]
    public void Decidir_Tentativa_DestinoEsperado(int tentativa, bool incerto) =>
        (DestinoDoPedidoAntigo.Decidir(tentativa) == DestinoDoPedidoDeEmailAntigo.AceiteIncerto).Should().Be(incerto);

    [Fact]
    public async Task Handle_PrimeiraTentativa_DevolveReferencia()
    {
        IRegistroDePedidosDeEmail registro = Substitute.For<IRegistroDePedidosDeEmail>();
        PedidoDeEmailDoFormatoAntigo mensagem = Mensagem();
        registro.RegistrarAsync(Arg.Any<IReadOnlyList<EnviarEmail>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<EntregarEmail>>([new(mensagem.MensagemId, mensagem.Finalidade)]));
        ConversaoDoPedidoAntigoDeEmail handler = Criar(registro, Substitute.For<IRegistroDeAceiteIncertoDeEmail>());
        IReadOnlyList<EntregarEmail> resultado = await handler.Handle(mensagem, new Envelope { Attempts = 1 }, default);
        resultado.Should().ContainSingle().Which.Should().Be(new EntregarEmail(mensagem.MensagemId, mensagem.Finalidade));
    }

    [Fact]
    public async Task Handle_SegundaTentativa_RegistraIncertoSemEntrega()
    {
        IRegistroDePedidosDeEmail registro = Substitute.For<IRegistroDePedidosDeEmail>();
        IRegistroDeAceiteIncertoDeEmail incertos = Substitute.For<IRegistroDeAceiteIncertoDeEmail>();
        PedidoDeEmailDoFormatoAntigo mensagem = Mensagem();
        IReadOnlyList<EntregarEmail> resultado = await Criar(registro, incertos).Handle(mensagem, new Envelope { Attempts = 2 }, default);
        resultado.Should().BeEmpty();
        await incertos.Received(1).RegistrarComAceiteIncertoAsync(mensagem.ParaEnviarEmail(), Arg.Any<CancellationToken>());
        await registro.DidNotReceive().RegistrarAsync(Arg.Any<IReadOnlyList<EnviarEmail>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PedidoJaRegistrado_NaoDevolveEntrega()
    {
        IRegistroDePedidosDeEmail registro = Substitute.For<IRegistroDePedidosDeEmail>();
        registro.RegistrarAsync(Arg.Any<IReadOnlyList<EnviarEmail>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<EntregarEmail>>([]));
        IReadOnlyList<EntregarEmail> resultado = await Criar(registro, Substitute.For<IRegistroDeAceiteIncertoDeEmail>())
            .Handle(Mensagem(), new Envelope { Attempts = 1 }, default);
        resultado.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_AceiteIncerto_RegistraSemConteudoDaMensagem()
    {
        IRegistroDeAceiteIncertoDeEmail incertos = Substitute.For<IRegistroDeAceiteIncertoDeEmail>();
        incertos.RegistrarComAceiteIncertoAsync(Arg.Any<EnviarEmail>(), default).Returns(true);
        ILogger<ConversaoDoPedidoAntigoDeEmail> logger = Substitute.For<ILogger<ConversaoDoPedidoAntigoDeEmail>>();
        logger.IsEnabled(LogLevel.Warning).Returns(true);
        PedidoDeEmailDoFormatoAntigo mensagem = Mensagem();
        ConversaoDoPedidoAntigoDeEmail handler = new(Substitute.For<IRegistroDePedidosDeEmail>(), incertos, logger);
        await handler.Handle(mensagem, new Envelope { Attempts = 2 }, default);
        logger.Received(1).Log(LogLevel.Warning, Arg.Any<EventId>(),
            Arg.Is<object>(s => RegistroSeguro(s.ToString()!, mensagem)), null, Arg.Any<Func<object, Exception?, string>>());
    }

    private static bool RegistroSeguro(string registro, PedidoDeEmailDoFormatoAntigo mensagem) =>
        registro.Contains(mensagem.MensagemId.ToString(), StringComparison.Ordinal)
        && registro.Contains("AceiteIncertoNaConversao", StringComparison.Ordinal)
        && !registro.Contains(mensagem.Finalidade, StringComparison.Ordinal)
        && !registro.Contains("pessoa@exemplo.test", StringComparison.Ordinal)
        && !registro.Contains("assunto", StringComparison.Ordinal)
        && !registro.Contains("texto", StringComparison.Ordinal);

    [Fact]
    public void Configure_FinalidadeDesconhecida_DescartaSemMensagemMorta()
    {
        HandlerChain cadeia = new(typeof(PedidoDeEmailDoFormatoAntigo), null!);
        ConversaoDoPedidoAntigoDeEmail.Configure(cadeia);
        FailureRule regra = cadeia.Failures.First(r => r.Match.Matches(new FinalidadeDeEmailDesconhecidaException()));
        regra.Should().ContainSingle();
        regra.Last().Describe().Should().Be("Discard finalidade desconhecida");
    }

    [Fact]
    public void Configure_FalhaTransitoria_DescartaSemMensagemMorta()
    {
        HandlerChain cadeia = new(typeof(PedidoDeEmailDoFormatoAntigo), null!);
        ConversaoDoPedidoAntigoDeEmail.Configure(cadeia);
        FailureRule regra = cadeia.Failures.Single(r => r.Match.Matches(new TimeoutException()));
        regra.Count().Should().Be(EntregaDeEmail.EsperasEmLinha.Length + 1);
        regra.Last().Describe().Should().Be("Discard conversão esgotada");
        regra.Select(acao => acao.Describe()).Should().NotContain("Move to error queue");
    }

    [Fact]
    public void MarcarComoAceiteIncerto_ComConteudo_PreservaCifra()
    {
        byte[] conteudo = [1, 2, 3];
        PedidoDeEmail pedido = new() { ConteudoCifrado = conteudo };
        DateTimeOffset instante = DateTimeOffset.UtcNow;
        pedido.MarcarComoAceiteIncerto(instante);
        pedido.ConteudoCifrado.Should().BeSameAs(conteudo);
        pedido.IncertoEm.Should().Be(instante);
        pedido.Situacao.Should().Be(SituacaoDoPedidoDeEmail.AceiteIncerto);
    }

    private static ConversaoDoPedidoAntigoDeEmail Criar(IRegistroDePedidosDeEmail registro, IRegistroDeAceiteIncertoDeEmail incertos) =>
        new(registro, incertos, NullLogger<ConversaoDoPedidoAntigoDeEmail>.Instance);

    private static PedidoDeEmailDoFormatoAntigo Mensagem() => new(Guid.NewGuid(), "pessoa@exemplo.test", "assunto", "texto", "html", "instalacao.codigo");
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

public sealed partial class ConfirmacaoDoEmailNaConvocacaoEndpointTests
{
    [Fact(DisplayName = "A confirmação do e-mail pede uma só vez os convites da banca")]
    public async Task Confirmar_ComOCodigoCerto_PedeOsConvitesUmaSoVez()
    {
        (CandidataInscritaDeTeste candidata, Guid convocacao) = await ConvocadaAsync(nameof(Confirmar_ComOCodigoCerto_PedeOsConvitesUmaSoVez));
        await using CandidataInscritaDeTeste descartada = candidata;
        Guid banca = Guid.NewGuid();
        IAgendaDasBancasRepository agenda = AgendaComBanca(banca);
        EmailsPedidos emails = new();
        using HttpClient cliente = ClienteComAgenda(candidata, emails, agenda);
        await SalvarOEnderecoAsync(candidata, convocacao);
        await LerAsync(candidata.PedirCodigoDoEmailAsync(convocacao, Habilitacao, NoGmail, cliente));
        JsonElement confirmado = await LerAsync(candidata.ConfirmarEmailAsync(convocacao, Habilitacao, emails.Codigo(), cliente));
        Situacao(confirmado).Should().Be("CONFIRMADO");
        await AguardarPedidoDeConvitesAsync(banca);
        await ConfirmarDeNovoSemConsultarBancasAsync(candidata, convocacao, emails.Codigo(), cliente, agenda);
        (await PedidosDeConvitesAsync(banca)).Should().ContainSingle();
    }

    private static async Task ConfirmarDeNovoSemConsultarBancasAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, string codigo, HttpClient cliente, IAgendaDasBancasRepository agenda)
    {
        JsonElement repetido = await LerAsync(candidata.ConfirmarEmailAsync(convocacao, Habilitacao, codigo, cliente));
        Situacao(repetido).Should().Be("CONFIRMADO");
        await agenda.Received(1).ListarBancasDaConvocacaoEmSessoesFuturasAsync(
            candidata.Processo.Id, convocacao, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    // A banca é só deste teste: a mensagem que a cita foi gravada junto com a confirmação.
    private Task AguardarPedidoDeConvitesAsync(Guid banca) => EsperaPorCondicao.AguardarAsync(
        async _ => (await PedidosDeConvitesAsync(banca)).Count > 0,
        TimeSpan.FromSeconds(30), () => Task.FromResult("O pedido de refazer os convites não foi gravado."));

    private async Task<IReadOnlyList<string>> PedidosDeConvitesAsync(Guid banca) =>
        [.. (await EstadoDaRetificacaoNoBanco.MensagensPendentesDoProcessoAsync(fixture.Factory.Services, banca))
            .Where(static tipo => tipo == typeof(RefazerConvitesDasBancas).FullName)];

    [Fact(DisplayName = "O código errado não consulta as bancas da convocação")]
    public async Task Confirmar_ComOCodigoErrado_NaoConsultaAsBancas()
    {
        (CandidataInscritaDeTeste candidata, Guid convocacao) = await ConvocadaAsync(nameof(Confirmar_ComOCodigoErrado_NaoConsultaAsBancas));
        await using CandidataInscritaDeTeste descartada = candidata;
        IAgendaDasBancasRepository agenda = AgendaComBanca(Guid.NewGuid());
        EmailsPedidos emails = new();
        using HttpClient cliente = ClienteComAgenda(candidata, emails, agenda);
        await SalvarOEnderecoAsync(candidata, convocacao);
        await LerAsync(candidata.PedirCodigoDoEmailAsync(convocacao, Habilitacao, NoGmail, cliente));
        await ConferirCodigoIncorretoAsync(candidata.ConfirmarEmailAsync(convocacao, Habilitacao, Errado(emails.Codigo()), cliente));
        await agenda.DidNotReceiveWithAnyArgs().ListarBancasDaConvocacaoEmSessoesFuturasAsync(default, default, default, default);
    }

    private static IAgendaDasBancasRepository AgendaComBanca(Guid banca)
    {
        IAgendaDasBancasRepository agenda = Substitute.For<IAgendaDasBancasRepository>();
        agenda.ListarBancasDaConvocacaoEmSessoesFuturasAsync(
            Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(new[] { banca });
        agenda.ListarSessoesFuturasComSalasAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<SessaoAgendada>());
        return agenda;
    }

    private static HttpClient ClienteComAgenda(CandidataInscritaDeTeste candidata, EmailsPedidos emails, IAgendaDasBancasRepository agenda) =>
        candidata.HostComServicos(servicos =>
        {
            ComPedido(servicos, "OPCIONAL", emails);
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(agenda));
        }).CreateClient();
}

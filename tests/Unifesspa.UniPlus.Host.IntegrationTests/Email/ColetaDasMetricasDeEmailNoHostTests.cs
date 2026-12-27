namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;


using AwesomeAssertions;

using MailKit.Net.Smtp;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Wolverine;

/// <summary>
/// As métricas do envio de e-mail pelo pipeline OpenTelemetry real do host, com um exportador em memória: a série dos
/// instantes existe desde a subida, antes de qualquer envio, e a entrega soma aceites e falhas por tipo e mede o atraso só do aceite.
/// </summary>
[Collection(MonolitoComMailpitCollection.Name)]
public sealed class ColetaDasMetricasDeEmailNoHostTests : IClassFixture<HostComColetaDeMetricasDeEmail>
{
    private readonly MonolitoComMailpitFixture _fixture;
    private readonly HostComColetaDeMetricasDeEmail _host;

    public ColetaDasMetricasDeEmailNoHostTests(MonolitoComMailpitFixture fixture, HostComColetaDeMetricasDeEmail host)
    {
        _fixture = fixture;
        _host = host;
    }

    [Fact(DisplayName = "Com o host iniciado e antes de qualquer envio, a coleta traz o último aceite e a última falha em zero")]
    public void AntesDeQualquerEnvio_OsInstantesVemEmZero()
    {
        IReadOnlyList<MedidaExportada> medidas = _host.Exportar(_fixture);

        medidas.Should().Contain(m => m.Instrumento == "uniplus.email.ultimo_aceite" && m.Valor == 0);
        medidas.Should().Contain(m => m.Instrumento == "uniplus.email.ultima_falha" && m.Valor == 0);
    }

    [Fact(DisplayName = "A entrega soma aceites e falhas por tipo e move os instantes no pipeline exportado")]
    public async Task Entrega_SomaAceitesEFalhasPorTipo()
    {
        TransporteFalso transporte = new();
        EntregaDeEmail entrega = ActivatorUtilities.CreateInstance<EntregaDeEmail>(_host.Obter(_fixture).Services, transporte);

        await EntregarUmAceiteEDuasFalhasAsync(entrega, transporte, _host.Obter(_fixture).Services);

        IReadOnlyList<MedidaExportada> medidas = _host.Exportar(_fixture);

        medidas.Single(m => m.Instrumento == "uniplus.email.aceitos").Valor.Should().Be(1);
        medidas.Single(m => m.Instrumento == "uniplus.email.atraso").Valor.Should().Be(1, "só o aceite mede o atraso");
        medidas.Single(m => m.Instrumento == "uniplus.email.falhas" && (string?)m.Etiquetas["tipo"] == "transitoria").Valor.Should().Be(1);
        medidas.Single(m => m.Instrumento == "uniplus.email.falhas" && (string?)m.Etiquetas["tipo"] == "permanente").Valor.Should().Be(1);
        medidas.Single(m => m.Instrumento == "uniplus.email.ultimo_aceite").Valor.Should().BeGreaterThan(0);
        medidas.Single(m => m.Instrumento == "uniplus.email.ultima_falha").Valor.Should().BeGreaterThanOrEqualTo(
            medidas.Single(m => m.Instrumento == "uniplus.email.ultimo_aceite").Valor);
    }

    private static async Task EntregarUmAceiteEDuasFalhasAsync(EntregaDeEmail entrega, TransporteFalso transporte, IServiceProvider servicos)
    {
        CatalogoDeFinalidadesDeEmail catalogo = servicos.GetRequiredService<CatalogoDeFinalidadesDeEmail>();
        EntregarEmail aceite = await PedidosDeEmailDeTeste.RegistrarAsync(servicos, NovaMensagem());
        await entrega.Handle(aceite, new Envelope(), catalogo, Options.Create(new EmailSmtpOptions()), servicos.GetRequiredService<ControleDeEnviosDeEmail>(), CancellationToken.None);
        transporte.Falha = new InvalidOperationException();
        EntregarEmail transitoria = await PedidosDeEmailDeTeste.RegistrarAsync(servicos, NovaMensagem());
        await ((Func<Task>)(() => entrega.Handle(transitoria, new Envelope(), catalogo, Options.Create(new EmailSmtpOptions()), servicos.GetRequiredService<ControleDeEnviosDeEmail>(), CancellationToken.None))).Should().ThrowAsync<FalhaNoEnvioDeEmailException>();
        transporte.Falha = new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, "550");
        EntregarEmail permanente = await PedidosDeEmailDeTeste.RegistrarAsync(servicos, NovaMensagem());
        await ((Func<Task>)(() => entrega.Handle(permanente, new Envelope(), catalogo, Options.Create(new EmailSmtpOptions()), servicos.GetRequiredService<ControleDeEnviosDeEmail>(), CancellationToken.None))).Should().ThrowAsync<EnvioDeEmailRecusadoException>();
    }

    private static EnviarEmail NovaMensagem() => EnviarEmail.Para(
        Email.Criar("helena@example.org").Value!, "Teste", "Corpo em texto.", "<p>Corpo em HTML.</p>", "instalacao.codigo");

    private sealed class TransporteFalso : ITransporteDeEmail
    {
        public Exception? Falha { get; set; }

        public async Task EnviarAsync(EnviarEmail mensagem, Func<Task> aoIniciarEnvio, Func<Task> aoAceitar, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(aoAceitar);
            if (Falha is not null)
            {
                throw Falha;
            }

            await aoIniciarEnvio();
            await aoAceitar();
        }
    }
}

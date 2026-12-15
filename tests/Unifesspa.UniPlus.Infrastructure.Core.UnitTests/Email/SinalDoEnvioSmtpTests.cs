namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using AwesomeAssertions;

using MailKit;
using MailKit.Net.Smtp;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using MimeKit;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

public sealed class SinalDoEnvioSmtpTests
{
    [Fact]
    public async Task EnviarAsync_AntesDaSubmissao_SinalizaAntesDeEnviar()
    {
        ISmtpClient cliente = Substitute.For<ISmtpClient>();
        bool iniciou = false;
        bool aceitou = false;
        cliente.SendAsync(Arg.Any<MimeMessage>(), Arg.Any<CancellationToken>(), Arg.Any<ITransferProgress>())
            .Returns(_ => { iniciou.Should().BeTrue(); aceitou.Should().BeFalse(); return Task.FromResult("ok"); });
        SmtpTransporteDeEmail transporte = CriarTransporte(cliente);
        EnviarEmail mensagem = EnviarEmail.Para(Email.Criar("helena@example.org").Value!, "Aviso", "Olá, Helena Bianca Sueli Rezende", "<p>Olá</p>", "instalacao.codigo");

        await transporte.EnviarAsync(mensagem, () => { iniciou = true; return Task.CompletedTask; }, () => { aceitou = true; return Task.CompletedTask; }, CancellationToken.None);

        aceitou.Should().BeTrue();
    }

    [Fact]
    public async Task EnviarAsync_GravacaoDoAceitePendente_AguardaAntesDeEncerrar()
    {
        ISmtpClient cliente = Substitute.For<ISmtpClient>();
        TaskCompletionSource aceite = new(TaskCreationOptions.RunContinuationsAsynchronously);
        EnviarEmail mensagem = EnviarEmail.Para(Email.Criar("helena@example.org").Value!, "Aviso", "Olá", "<p>Olá</p>", "instalacao.codigo");
        Task envio = CriarTransporte(cliente).EnviarAsync(mensagem, () => Task.CompletedTask, () => aceite.Task, default);
        envio.IsCompleted.Should().BeFalse();
        await cliente.DidNotReceiveWithAnyArgs().DisconnectAsync(default, default);
        aceite.SetResult();
        await envio;
        await cliente.Received(1).DisconnectAsync(true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnviarAsync_FalhaNaConexao_NaoSinalizaInicio()
    {
        ISmtpClient cliente = Substitute.For<ISmtpClient>();
        cliente.ConnectAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<MailKit.Security.SecureSocketOptions>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new IOException());
        bool iniciou = false;
        EnviarEmail mensagem = EnviarEmail.Para(Email.Criar("helena@example.org").Value!, "Aviso", "Olá", "<p>Olá</p>", "instalacao.codigo");

        Func<Task> envio = () => CriarTransporte(cliente).EnviarAsync(mensagem, () => { iniciou = true; return Task.CompletedTask; }, () => Task.CompletedTask, CancellationToken.None);

        await envio.Should().ThrowAsync<IOException>();
        iniciou.Should().BeFalse();
    }

    private static SmtpTransporteDeEmail CriarTransporte(ISmtpClient cliente) => new(
        Options.Create(new EmailSmtpOptions { Host = "relay.example.org", Remetente = "avisos@example.org" }),
        NullLogger<SmtpTransporteDeEmail>.Instance, () => cliente);
}

namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using AwesomeAssertions;

using MailKit.Net.Smtp;

using Unifesspa.UniPlus.Infrastructure.Core.Email;

public sealed class ClassificacaoDaFalhaDeEnvioTests
{
    [Fact]
    public void Classificar_FalhaAntesDoEnvio_Transitoria() =>
        ClassificacaoDaFalhaDeEnvio.Classificar(new IOException(), false).Should().Be(ResultadoDaFalhaDeEnvio.Transitoria);

    [Fact]
    public void Classificar_FalhaDepoisDoInicio_AceiteIncerto() =>
        ClassificacaoDaFalhaDeEnvio.Classificar(new IOException(), true).Should().Be(ResultadoDaFalhaDeEnvio.AceiteIncerto);

    [Fact]
    public void Classificar_RespostaSmtpTemporaria_Transitoria() =>
        ClassificacaoDaFalhaDeEnvio.Classificar(new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxBusy, "recusado"), true)
            .Should().Be(ResultadoDaFalhaDeEnvio.Transitoria);

    [Fact]
    public void Classificar_RespostaSmtpPermanente_Permanente() =>
        ClassificacaoDaFalhaDeEnvio.Classificar(new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, "recusado"), true)
            .Should().Be(ResultadoDaFalhaDeEnvio.Permanente);
    [Theory]
    [InlineData(100)]
    [InlineData(250)]
    [InlineData(354)]
    [InlineData(600)]
    public void Classificar_RespostaSmtpSemRecusaComprovada_AceiteIncerto(int status) =>
        ClassificacaoDaFalhaDeEnvio.Classificar(new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, (SmtpStatusCode)status, "resposta"), true)
            .Should().Be(ResultadoDaFalhaDeEnvio.AceiteIncerto);
}

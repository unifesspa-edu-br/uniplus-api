namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using MailKit.Net.Smtp;

using MimeKit;

internal enum ResultadoDaFalhaDeEnvio
{
    Transitoria,
    Permanente,
    AceiteIncerto,
}

internal static class ClassificacaoDaFalhaDeEnvio
{
    public static ResultadoDaFalhaDeEnvio Classificar(Exception falha, bool iniciouEnvio)
    {
        ArgumentNullException.ThrowIfNull(falha);
        if (falha is SmtpCommandException resposta)
        {
            return resposta.StatusCode >= (SmtpStatusCode)500
                ? ResultadoDaFalhaDeEnvio.Permanente : ResultadoDaFalhaDeEnvio.Transitoria;
        }

        if (iniciouEnvio)
        {
            return ResultadoDaFalhaDeEnvio.AceiteIncerto;
        }

        return falha is ParseException ? ResultadoDaFalhaDeEnvio.Permanente : ResultadoDaFalhaDeEnvio.Transitoria;
    }
}

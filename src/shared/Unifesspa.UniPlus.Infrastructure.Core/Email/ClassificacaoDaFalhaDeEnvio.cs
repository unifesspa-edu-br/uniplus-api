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
            return ClassificarResposta((int)resposta.StatusCode);
        }

        if (iniciouEnvio)
        {
            return ResultadoDaFalhaDeEnvio.AceiteIncerto;
        }

        return falha is ParseException ? ResultadoDaFalhaDeEnvio.Permanente : ResultadoDaFalhaDeEnvio.Transitoria;
    }
    private static ResultadoDaFalhaDeEnvio ClassificarResposta(int status) => status switch
    {
        >= 400 and <= 499 => ResultadoDaFalhaDeEnvio.Transitoria,
        >= 500 and <= 599 => ResultadoDaFalhaDeEnvio.Permanente,
        _ => ResultadoDaFalhaDeEnvio.AceiteIncerto,
    };
}

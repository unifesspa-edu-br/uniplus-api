namespace Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;

using System.Globalization;

using Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Application.Abstractions.Email;

/// <summary>O e-mail que leva o código. Não traz nome da pessoa nem do processo.</summary>
internal static class MensagemDoCodigoDoEmail
{
    private const string Assunto = "Código de confirmação do seu endereço no Uni+";
    private const string Aviso = "Se você não pediu este código, ignore esta mensagem.";

    public static EnviarEmail Para(Guid pedidoId, Email destinatario, string codigo, DateTimeOffset venceNoHorarioDeBelem)
    {
        string validade = "Ele vale até "
            + venceNoHorarioDeBelem.ToString("HH:mm 'de' dd/MM/yyyy", CultureInfo.InvariantCulture)
            + " (horário de Belém).";

        return EnviarEmail.Para(
            pedidoId,
            destinatario,
            Assunto,
            $"Seu código de confirmação é {codigo}. {validade} {Aviso}",
            $"<p>Seu código de confirmação é <b>{codigo}</b>.</p><p>{validade}</p><p>{Aviso}</p>",
            FinalidadesDeEmailDaSelecao.CodigoDeConfirmacaoDoEmail);
    }
}

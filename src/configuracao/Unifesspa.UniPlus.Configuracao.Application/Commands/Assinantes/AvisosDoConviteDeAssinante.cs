namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using System.Net;
using System.Security.Cryptography;
using System.Text;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// O e-mail que convida a pessoa a confirmar o papel de assinante. Traz só o nome da unidade e o endereço do convite:
/// nunca o CPF nem o telefone, que o destinatário já conhece e que não devem circular por e-mail.
/// </summary>
internal static class AvisosDoConviteDeAssinante
{
    internal const string FinalidadeDoConvite = "assinantes.convite-de-aceite";

    public static string Link(string baseUrl, Guid referenciaDoConvite) =>
        $"{baseUrl.TrimEnd('/')}#referencia={referenciaDoConvite:D}";

    /// <summary>O identificador do pedido, derivado do cadastro e da versão que ele terá, para a reentrega ser segura.</summary>
    public static Guid IdentificadorDoPedido(Guid cadastroId, int versaoDoCadastro) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"convite-de-assinante:{cadastroId:N}:{versaoDoCadastro}"))[..16]);

    public static EnviarEmail Montar(Guid pedidoId, Email destinatario, string nomeDaUnidade, string link)
    {
        string texto =
            $"A unidade {nomeDaUnidade} cadastrou você no Uni+ para assinar documentos.\n\n"
            + $"Para confirmar o aceite desse papel, abra o endereço abaixo e entre com a sua conta institucional:\n{link}\n\n"
            + "Se você não esperava este convite, ignore esta mensagem.";
        string html =
            $"<p>A unidade {WebUtility.HtmlEncode(nomeDaUnidade)} cadastrou você no Uni+ para assinar documentos.</p>"
            + $"<p>Para confirmar o aceite desse papel, abra o endereço abaixo e entre com a sua conta institucional:</p>"
            + $"<p><a href=\"{WebUtility.HtmlEncode(link)}\">{WebUtility.HtmlEncode(link)}</a></p>"
            + "<p>Se você não esperava este convite, ignore esta mensagem.</p>";

        return EnviarEmail.Para(pedidoId, destinatario, "Convite para assinar documentos no Uni+", texto, html, FinalidadeDoConvite);
    }
}

namespace Unifesspa.UniPlus.Application.Abstractions.Email;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// Conteúdo de um e-mail institucional montado em memória pelo produtor. A fila recebe apenas
/// <see cref="EntregarEmail"/>, com a referência e a finalidade do pedido.
/// </summary>
/// <remarks>
/// O <see cref="Destinatario"/> vem de dado confiável — o e-mail verificado do token ou o cadastro —, nunca de texto
/// livre da requisição. A exceção é o código que confirma um endereço: ele vai ao endereço que a própria pessoa informou
/// no formulário dela, ainda por confirmar. Não existe endpoint de envio; a garantia está em cada chamador. Use
/// <see cref="Para"/> para
/// montar a partir do <see cref="Email"/> já validado.
/// </remarks>
/// <param name="MensagemId">Identifica o pedido no log e na reentrega.</param>
/// <param name="Destinatario">Endereço já validado e normalizado.</param>
/// <param name="Assunto">Assunto da mensagem. Nunca vai para o log.</param>
/// <param name="CorpoTexto">Versão em texto simples. Nunca vai para o log.</param>
/// <param name="CorpoHtml">Versão em HTML. Nunca vai para o log.</param>
/// <param name="Finalidade">Texto curto e estável que descreve o motivo do envio (ex.: <c>instalacao.codigo</c>); é o que o log registra.</param>
public sealed record EnviarEmail(
    Guid MensagemId,
    string Destinatario,
    string Assunto,
    string CorpoTexto,
    string CorpoHtml,
    string Finalidade)
{
    public static EnviarEmail Para(
        Email destinatario,
        string assunto,
        string corpoTexto,
        string corpoHtml,
        string finalidade) =>
        Para(Guid.CreateVersion7(), destinatario, assunto, corpoTexto, corpoHtml, finalidade);

    /// <summary>
    /// A mesma mensagem com o identificador que quem a monta já derivou do dado: o mesmo dado avisado duas vezes tem o
    /// mesmo identificador e, portanto, o mesmo <c>Message-ID</c> no SMTP.
    /// </summary>
    public static EnviarEmail Para(
        Guid mensagemId,
        Email destinatario,
        string assunto,
        string corpoTexto,
        string corpoHtml,
        string finalidade)
    {
        ArgumentNullException.ThrowIfNull(destinatario);
        ArgumentException.ThrowIfNullOrWhiteSpace(assunto);
        ArgumentException.ThrowIfNullOrWhiteSpace(corpoTexto);
        ArgumentException.ThrowIfNullOrWhiteSpace(corpoHtml);
        ArgumentException.ThrowIfNullOrWhiteSpace(finalidade);

        return new EnviarEmail(mensagemId, destinatario.Valor, assunto, corpoTexto, corpoHtml, finalidade);
    }
}

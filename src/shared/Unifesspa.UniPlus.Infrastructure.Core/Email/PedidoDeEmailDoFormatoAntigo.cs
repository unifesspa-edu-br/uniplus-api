namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Unifesspa.UniPlus.Application.Abstractions.Email;

using Wolverine.Attributes;

// Recebe apenas pedidos deixados pela versão anterior; nenhum módulo publica este tipo.
// EnviarEmail permanece sem tratador e sem rota (ADR-0192).
[MessageIdentity("Unifesspa.UniPlus.Application.Abstractions.Email.EnviarEmail")]
public sealed record PedidoDeEmailDoFormatoAntigo(
    Guid MensagemId, string Destinatario, string Assunto, string CorpoTexto, string CorpoHtml, string Finalidade)
{
    public EnviarEmail ParaEnviarEmail() => new(MensagemId, Destinatario, Assunto, CorpoTexto, CorpoHtml, Finalidade);
}

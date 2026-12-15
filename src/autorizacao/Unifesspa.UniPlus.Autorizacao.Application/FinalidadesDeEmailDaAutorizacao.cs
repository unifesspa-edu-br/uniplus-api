namespace Unifesspa.UniPlus.Autorizacao.Application;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Autorizacao.Application.Avisos;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Instalacoes;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;

internal sealed class FinalidadesDeEmailDaAutorizacao : IFinalidadesDeEmailDoModulo
{
    public string Modulo => ModuloEmissorDeEmailDaAutorizacao.Nome;

    public IReadOnlyCollection<string> Finalidades { get; } = Array.AsReadOnly(
        Enum.GetValues<TipoDeAviso>().Select(tipo => tipo.Finalidade())
            .Concat(TextosDoAvisoDoPedido.Finalidades)
            .Append(MensagemDoCodigoDeConfirmacao.Finalidade)
            .ToArray());
}

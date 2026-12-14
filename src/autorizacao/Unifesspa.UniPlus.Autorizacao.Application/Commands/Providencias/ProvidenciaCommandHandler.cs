namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Providencias;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Os handlers dos atos da providência. Quem age é o sujeito autenticado: sem emissor e conta nada é gravado, e a recusa não
/// vira 500. Os casos de uso vivem em <see cref="AberturaDaProvidencia"/>, <see cref="RespostaDaProvidencia"/> e
/// <see cref="AtendimentoDaProvidencia"/>; os avisos saem como mensagens de saída, no outbox da mesma transação.
/// </summary>
public static class ProvidenciaCommandHandler
{
    public static async Task<(Result<ProvidenciaDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        SolicitarProvidenciaCommand command, AberturaDaProvidencia abertura, IUserContext userContext, IRegistroDePedidosDeEmail registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(abertura);
        ArgumentNullException.ThrowIfNull(userContext);

        (Result<ProvidenciaDto> resposta, IEnumerable<object> mensagens) = IdentidadeDoToken.PessoaDe(userContext) is { } solicitante
            ? await abertura.AbrirAsync(command, solicitante, cancellationToken).ConfigureAwait(false)
            : AutorNaoIdentificado();
        return (resposta, await registro.ConverterAsync(mensagens, cancellationToken).ConfigureAwait(false));
    }

    public static async Task<(Result<ProvidenciaDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        ResponderProvidenciaCommand command, RespostaDaProvidencia servico, IUserContext userContext, IRegistroDePedidosDeEmail registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(servico);
        ArgumentNullException.ThrowIfNull(userContext);

        (Result<ProvidenciaDto> resposta, IEnumerable<object> mensagens) = IdentidadeDoToken.De(userContext) is { } quemResponde
            ? await servico.ResponderAsync(command, quemResponde, cancellationToken).ConfigureAwait(false)
            : AutorNaoIdentificado();
        return (resposta, await registro.ConverterAsync(mensagens, cancellationToken).ConfigureAwait(false));
    }

    public static async Task<(Result<ProvidenciaDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        AtenderProvidenciaCommand command, AtendimentoDaProvidencia atendimento, IUserContext userContext, IRegistroDePedidosDeEmail registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(atendimento);
        ArgumentNullException.ThrowIfNull(userContext);

        (Result<ProvidenciaDto> resposta, IEnumerable<object> mensagens) = IdentidadeDoToken.De(userContext) is { } quemAtende
            ? await atendimento.AtenderAsync(command, quemAtende, cancellationToken).ConfigureAwait(false)
            : AutorNaoIdentificado();
        return (resposta, await registro.ConverterAsync(mensagens, cancellationToken).ConfigureAwait(false));
    }

    private static (Result<ProvidenciaDto> Resposta, IEnumerable<object> Mensagens) AutorNaoIdentificado() =>
        (Result<ProvidenciaDto>.Failure(ProvidenciaHandlerErros.AutorNaoIdentificado()), []);
}

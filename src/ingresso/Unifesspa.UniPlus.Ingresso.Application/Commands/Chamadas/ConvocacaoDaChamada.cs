namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// O ato de convocação da chamada, que a Seleção confere e registra. As recusas voltam com o campo no lugar em que o
/// pedido de publicação da chamada o traz.
/// </summary>
public sealed class ConvocacaoDaChamada(IAtoDaChamada atos)
{
    private const string CampoDoAto = "ato";

    internal async Task<Result<IReadOnlyList<FieldError>>> ConferirAsync(
        PublicarChamadaCommand command, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<FieldError>> conferido = await atos.ConferirAsync(Pedido(command), cancellationToken).ConfigureAwait(false);

        return conferido.IsFailure
            ? conferido
            : Result<IReadOnlyList<FieldError>>.Success(NoCampoDoAto(conferido.Value!));
    }

    /// <summary>Registra o ato ligado à chamada, sem gravar, e devolve as mensagens a enviar com a gravação.</summary>
    internal async Task<Result<IReadOnlyList<object>>> RegistrarAsync(
        PublicarChamadaCommand command, Chamada chamada, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<object>> registrado = await atos
            .RegistrarAsync(Pedido(command), chamada.Id, chamada.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);

        return registrado.IsFailure
            ? Result<IReadOnlyList<object>>.ValidationFailure(NoCampoDoAto(registrado.Errors))
            : registrado;
    }

    /// <summary>A recusa do ato que corresponde ao conflito da gravação, ou nula quando o conflito não é dele.</summary>
    internal DomainError? TraduzirConflitoDaGravacao(Exception excecao) => atos.TraduzirConflitoDaGravacao(excecao);

    private static PedidoDoAtoDaChamada Pedido(PublicarChamadaCommand command) => new(
        command.ProcessoSeletivoId, command.FaseId, command.Ato.Numero, command.Ato.DataDoAto, command.Ato.Assinante,
        command.Ato.DocumentoPrincipalId, command.Ato.Anexos);

    // A recusa sem campo continua sem ele: é do edital ou do processo, e não de algo que o pedido informou.
    private static IReadOnlyList<FieldError> NoCampoDoAto(IReadOnlyList<FieldError> recusas) =>
        [.. recusas.Select(static recusa => recusa.NoCaminhoDe(CampoDoAto))];
}

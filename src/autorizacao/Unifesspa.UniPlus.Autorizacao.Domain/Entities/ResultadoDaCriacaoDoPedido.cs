namespace Unifesspa.UniPlus.Autorizacao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O que a criação do pedido devolve: o pedido, ou todas as recusas que o domínio conferiu, e o e-mail do beneficiário que
/// ele aceitou, para quem confere o pedido ativo igual. A recusa do solicitante vem à parte: ela vale sozinha, antes de qualquer
/// outra conferência.
/// </summary>
public sealed class ResultadoDaCriacaoDoPedido
{
    private ResultadoDaCriacaoDoPedido(
        PedidoDeConcessao? pedido, IReadOnlyList<FieldError> erros, string? emailAceito, bool perfilAceito, DomainError? recusaDoSolicitante)
    {
        Value = pedido;
        Errors = erros;
        EmailAceito = emailAceito;
        PerfilAceito = perfilAceito;
        RecusaDoSolicitante = recusaDoSolicitante;
    }

    /// <summary>O pedido criado; nulo quando houve recusa.</summary>
    public PedidoDeConcessao? Value { get; }

    /// <summary>As recusas, na ordem em que foram conferidas; vazia quando o pedido foi criado.</summary>
    public IReadOnlyList<FieldError> Errors { get; }

    /// <summary>O e-mail do beneficiário, normalizado; nulo quando ele foi recusado ou não chegou a ser conferido.</summary>
    public string? EmailAceito { get; }

    /// <summary>O perfil existe e aceita pedido: está ativo e tem versão em vigor.</summary>
    public bool PerfilAceito { get; }

    /// <summary>A sessão do solicitante não pode pedir para outra pessoa; só esta recusa é devolvida.</summary>
    public DomainError? RecusaDoSolicitante { get; }

    public bool IsSuccess => Value is not null;

    public bool IsFailure => !IsSuccess;

    public DomainError? Error => Errors.Count > 0 ? Errors[0].Error : null;

    internal static ResultadoDaCriacaoDoPedido Criado(PedidoDeConcessao pedido, string emailAceito) =>
        new(pedido, [], emailAceito, perfilAceito: true, recusaDoSolicitante: null);

    internal static ResultadoDaCriacaoDoPedido Recusado(IReadOnlyList<FieldError> erros, string? emailAceito, bool perfilAceito) =>
        new(null, erros, emailAceito, perfilAceito, recusaDoSolicitante: null);

    internal static ResultadoDaCriacaoDoPedido SolicitanteRecusado(DomainError recusa) =>
        new(null, [new FieldError(null, recusa)], emailAceito: null, perfilAceito: false, recusa);
}

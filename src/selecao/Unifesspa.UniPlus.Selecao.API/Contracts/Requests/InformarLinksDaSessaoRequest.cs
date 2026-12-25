namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

/// <summary>Pedido para informar à mão os links das salas de uma sessão. O link não enviado fica como está, e não há como apagar um.</summary>
/// <param name="LinkDaEntrevista">A sala em que a pessoa convocada é ouvida.</param>
/// <param name="LinkDaDiscussao">A sala em que só a banca se reúne.</param>
public sealed record InformarLinksDaSessaoRequest(string? LinkDaEntrevista, string? LinkDaDiscussao)
{
    /// <inheritdoc />
    public override string ToString() => nameof(InformarLinksDaSessaoRequest);
}

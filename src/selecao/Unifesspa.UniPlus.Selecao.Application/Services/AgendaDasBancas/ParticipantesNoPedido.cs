namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>As convocações do pedido e a recusa da quantidade delas. A repetição é conferida com as demais, na ordem do pedido.</summary>
internal sealed record ParticipantesNoPedido(IReadOnlyList<ParticipantePedido> Todos, IReadOnlyList<FieldError> Recusas)
{
    internal const int Maximo = 100;
    private const string Campo = "participantes";

    internal bool QuantidadeAceita => Recusas.Count == 0;

    /// <summary>As convocações que se leem e se bloqueiam: nenhuma, quando a quantidade foi recusada.</summary>
    internal IReadOnlyList<ParticipantePedido> AConsultar => QuantidadeAceita ? Todos : [];

    internal IReadOnlyCollection<Guid> ConvocacaoIds => [.. AConsultar.Select(static participante => participante.ConvocacaoId).Distinct()];

    internal static ParticipantesNoPedido De(IReadOnlyList<ParticipantePedido>? pedidos) => new(pedidos ?? [], [.. DaQuantidade(pedidos?.Count ?? 0)]);

    private static IEnumerable<FieldError> DaQuantidade(int quantidade) => quantidade switch
    {
        0 => [new(Campo, new DomainError(CodigosDeValidacao.Obrigatorio, "Informe ao menos uma pessoa para a sessão."))],
        > Maximo => [new(Campo, new DomainError(CodigosDeValidacao.Tamanho, $"Informe até {Maximo} pessoas em cada pedido."))],
        _ => [],
    };
}

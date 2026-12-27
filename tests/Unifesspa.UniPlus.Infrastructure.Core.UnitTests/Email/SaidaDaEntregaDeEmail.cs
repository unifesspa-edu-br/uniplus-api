namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using Unifesspa.UniPlus.Application.Abstractions.Email;

using Wolverine;

internal static class SaidaDaEntregaDeEmail
{
    public static async Task<IReadOnlyList<DeliveryMessage<EntregarEmail>>> NaFilaComum(this Task<IReadOnlyList<object>> entrega) =>
        [.. (await entrega.ConfigureAwait(false)).Cast<DeliveryMessage<EntregarEmail>>()];
}

namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using System.Globalization;

using Wolverine;

internal static class TentativaLidaPelaConversao
{
    internal static int Obter(Envelope entrega)
    {
        const string chave = "uniplus-tentativa-lida";
        if (!entrega.Headers.TryGetValue(chave, out string? valor))
        {
            valor = entrega.Attempts.ToString(CultureInfo.InvariantCulture);
            entrega.Headers[chave] = valor;
        }
        return int.Parse(valor!, CultureInfo.InvariantCulture);
    }
}

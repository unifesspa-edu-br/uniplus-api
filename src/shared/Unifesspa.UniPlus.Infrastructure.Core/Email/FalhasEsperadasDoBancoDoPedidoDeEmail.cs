namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using System.Data.Common;

/// <summary>
/// As falhas de banco, de tempo esgotado e de entrada e saída que a entrega e a limpeza dos pedidos de e-mail
/// tratam e repetem; qualquer outra falha é defeito e se propaga.
/// </summary>
internal static class FalhasEsperadasDoBancoDoPedidoDeEmail
{
    public static bool Eh(Exception falha) => falha is DbException or TimeoutException or IOException;
}

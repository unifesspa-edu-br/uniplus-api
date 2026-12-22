namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public static class RestricaoDoTextoCifrado
{
    /// <summary>O limite das colunas que guardam textos de até 500 caracteres.</summary>
    public const int LimitePadraoEmBytes = 2800;

    public static string Tamanho(string coluna, int limiteEmBytes = LimitePadraoEmBytes) =>
        $"octet_length({coluna}) > 0 AND octet_length({coluna}) <= {limiteEmBytes}";
}

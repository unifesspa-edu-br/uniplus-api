namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RestricaoDoTextoCifrado
{
    /// <summary>O limite das colunas que guardam textos de até 500 caracteres.</summary>
    public const int LimitePadraoEmBytes = 2800;

    public static string Tamanho(string coluna, int limiteEmBytes = LimitePadraoEmBytes) =>
        $"octet_length({coluna}) > 0 AND octet_length({coluna}) <= {limiteEmBytes}";

    /// <summary>Para o conteúdo do parecer, que não tem tamanho máximo.</summary>
    public static string NaoVazio(string coluna) => $"octet_length({coluna}) > 0";

    public static string TamanhoDasMarcacoes(string coluna) => Tamanho(coluna, ConteudoCifradoDasMarcacoes.TamanhoMaximoEmBytes);

    public static string TamanhoDoLink(string coluna) => Tamanho(coluna, LinkDaSalaCifrado.TamanhoMaximoEmBytes);

    public static string TamanhoDaConferencia(string coluna) => Tamanho(coluna, ConteudoCifradoDaConferencia.TamanhoMaximoEmBytes);
}

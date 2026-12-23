namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RestricaoDoTextoCifrado
{
    public static string Tamanho(string coluna) => Tamanho(coluna, TextoSensivelCifrado.TamanhoMaximoEmBytes);

    public static string TamanhoDoParecer(string coluna) => Tamanho(coluna, ConteudoCifradoDoParecer.TamanhoMaximoEmBytes);

    public static string TamanhoDasMarcacoes(string coluna) => Tamanho(coluna, ConteudoCifradoDasMarcacoes.TamanhoMaximoEmBytes);

    private static string Tamanho(string coluna, int maximoEmBytes) =>
        $"octet_length({coluna}) > 0 AND octet_length({coluna}) <= {maximoEmBytes}";
}

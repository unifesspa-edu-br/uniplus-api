namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RestricaoDoTextoCifrado
{
    public static string Tamanho(string coluna) =>
        $"octet_length({coluna}) > 0 AND octet_length({coluna}) <= {TextoSensivelCifrado.TamanhoMaximoEmBytes}";
}

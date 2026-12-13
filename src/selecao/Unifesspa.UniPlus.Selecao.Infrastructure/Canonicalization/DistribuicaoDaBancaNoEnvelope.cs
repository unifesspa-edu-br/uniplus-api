namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Escreve o limite de cadastros por avaliador e a forma de atribuição da banca; a banca que não os declara leva null nas duas chaves.</summary>
internal static class DistribuicaoDaBancaNoEnvelope
{
    internal static void Escrever(JsonObject banca, int? limite, FormaDeAtribuicaoAosAvaliadores? forma)
    {
        banca["limiteDeCadastrosPorAvaliador"] = limite;
        banca["formaDeAtribuicaoAosAvaliadores"] = forma?.Codigo();
        ContextoDosRotulos.Acrescentar(banca, "formaDeAtribuicaoAosAvaliadores", forma);
    }
}

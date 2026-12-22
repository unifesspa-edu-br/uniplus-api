namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ChavesNoEnvelope
{
    internal static ChaveLocal Ler(LeitorEnvelope leitor, JsonObject item, string caminho)
    {
        string texto = leitor.TextoNaoVazio(item, "chave", caminho, ChaveLocal.ComprimentoMaximo);
        if (leitor.Falhou)
        {
            return default;
        }

        return Converter(leitor, texto, $"{caminho}.chave");
    }

    internal static ChaveLocal? LerOpcional(LeitorEnvelope leitor, JsonObject item, string campo, string caminho)
    {
        string? texto = leitor.TextoOpcional(item, campo, caminho, ChaveLocal.ComprimentoMaximo);
        return texto is null || leitor.Falhou ? null : Converter(leitor, texto, $"{caminho}.{campo}");
    }

    private static ChaveLocal Converter(LeitorEnvelope leitor, string texto, string caminho)
    {
        Result<ChaveLocal> chave = ChaveLocal.Criar(texto);
        return chave.IsSuccess ? chave.Value : leitor.Malformado<ChaveLocal>(caminho, "a chave deve começar por letra minúscula e conter apenas letras minúsculas, números e sublinhados entre palavras, com até 64 caracteres.");
    }

    internal static void ExigirUnicas(LeitorEnvelope leitor, IEnumerable<ChaveLocal> chaves, string caminho)
    {
        HashSet<ChaveLocal> encontradas = [];
        foreach (ChaveLocal chave in chaves)
        {
            if (!encontradas.Add(chave))
            {
                leitor.Malformado<object>(caminho, "a chave aparece mais de uma vez.");
                return;
            }
        }
    }
}

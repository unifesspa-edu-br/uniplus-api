namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class LeituraDoModeloDaExigencia
{
    internal static IReadOnlyDictionary<Guid, ModeloDaExigencia> Ler(LeitorEnvelope leitor, JsonObject payload)
    {
        Dictionary<Guid, ModeloDaExigencia> modelos = [];
        if (leitor.Falhou || payload["documentosExigidos"] is not JsonObject bloco || bloco["exigencias"] is not JsonArray exigencias)
        {
            return modelos;
        }
        for (int indice = 0; indice < exigencias.Count && !leitor.Falhou; indice++)
        {
            AcrescentarModelo(leitor, exigencias, indice, modelos);
        }
        return modelos;
    }

    private static void AcrescentarModelo(LeitorEnvelope leitor, JsonArray exigencias, int indice, Dictionary<Guid, ModeloDaExigencia> modelos)
    {
        string path = $"documentosExigidos.exigencias[{indice}]";
        JsonObject item = leitor.ItemObjeto(exigencias, indice, "documentosExigidos.exigencias");
        ModeloDaExigencia? modelo = LerModelo(leitor, item, path);
        if (modelo is not null)
        {
            modelos[leitor.Identificador(item, "exigenciaId", path)] = modelo;
        }
    }

    internal static ModeloDaExigencia? LerModelo(LeitorEnvelope leitor, JsonObject item, string path)
    {
        JsonObject? modelo = leitor.ObjetoOpcional(item, "modelo", path);
        if (modelo is null)
        {
            return null;
        }
        string caminho = $"{path}.modelo";
        leitor.ExigirChaves(modelo, caminho, "modeloId", "nome", "arquivos");
        Guid id = leitor.Identificador(modelo, "modeloId", caminho);
        string nome = leitor.TextoNaoVazio(modelo, "nome", caminho, LimitesDoEnvelope.NomeDoModeloDeDocumento);
        JsonArray arquivos = leitor.Array(modelo, "arquivos", caminho);
        IReadOnlyList<ArquivoDoModeloDaExigencia>? lidos = leitor.Falhou ? null : LerArquivos(leitor, arquivos, caminho + ".arquivos");
        return leitor.Falhou || lidos is null ? null : new ModeloDaExigencia(id, nome, lidos);
    }

    private static IReadOnlyList<ArquivoDoModeloDaExigencia>? LerArquivos(LeitorEnvelope leitor, JsonArray arquivos, string caminho)
    {
        if (arquivos.Count is < 1 or > LimitesDoModeloDeDocumento.QuantidadeMaximaDeArquivos)
        {
            return leitor.Malformado<IReadOnlyList<ArquivoDoModeloDaExigencia>>(caminho, $"esperado de um a {LimitesDoModeloDeDocumento.QuantidadeMaximaDeArquivos} arquivos.");
        }
        List<ArquivoDoModeloDaExigencia> lidos = [];
        for (int indice = 0; indice < arquivos.Count && !leitor.Falhou; indice++)
        {
            if (LerArquivo(leitor, arquivos, indice, caminho) is { } arquivo)
                lidos.Add(arquivo);
        }
        if (leitor.Falhou) return null;
        return lidos.Select(static a => a.Formato).Distinct().Count() == lidos.Count
            ? lidos : leitor.Malformado<IReadOnlyList<ArquivoDoModeloDaExigencia>>(caminho, "há formatos repetidos.");
    }

    private static ArquivoDoModeloDaExigencia? LerArquivo(LeitorEnvelope leitor, JsonArray arquivos, int indice, string caminho)
    {
        string path = $"{caminho}[{indice}]";
        JsonObject item = leitor.ItemObjeto(arquivos, indice, caminho);
        leitor.ExigirChaves(item, path, "formato", "tamanhoBytes", "hashSha256", "chaveNoAcervo");
        FormatoDoArquivoDoModelo formato = leitor.CodigoDeContrato<FormatoDoArquivoDoModelo>(item, "formato", path);
        string hash = leitor.TextoNaoVazio(item, "hashSha256", path, 64);
        string chave = leitor.TextoNaoVazio(item, "chaveNoAcervo", path, LimitesDoEnvelope.ChaveNoAcervoDoModelo);
        if (leitor.Falhou) return null;
        if (item["tamanhoBytes"] is not JsonValue valor || !valor.TryGetValue<long>(out long tamanho) || tamanho <= 0)
            return leitor.Malformado<ArquivoDoModeloDaExigencia>(path + ".tamanhoBytes", "deve ser um inteiro maior que zero.");
        if (!LeituraDasExigencias.EhSha256Hexadecimal(hash))
            return leitor.Malformado<ArquivoDoModeloDaExigencia>(path + ".hashSha256", "deve ser um hash SHA-256 em hexadecimal.");
        return new ArquivoDoModeloDaExigencia(formato, tamanho, hash, chave);
    }
}

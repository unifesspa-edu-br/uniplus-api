namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As bancas que cada publicação prevista da fase e da etapa cita: a banca responsável (chave e identidade) e a lista das que publicam,
/// cada uma com a chave e a identidade, ambas anuláveis quando a banca não existia mais no processo. O envelope 0.0.60 as guarda e as
/// exige, com null e lista vazia explícitos; o 0.0.59 as recusa, e a leitura assume a publicação sem banca citada.
/// </summary>
internal static class BancasDaPublicacaoPrevistaNoEnvelope
{
    private const string ChaveDaResponsavel = "bancaResponsavelChave";
    private const string IdDaResponsavel = "bancaResponsavelId";
    private const string ListaDasQuePublicam = "bancasQuePublicam";

    private static readonly string[] ChavesDaVersaoAtual = [ChaveDaResponsavel, IdDaResponsavel, ListaDasQuePublicam];

    /// <summary>As chaves que a versão acrescenta ao produto da publicação prevista; nas versões que não as guardam, são recusadas.</summary>
    internal static string[] ChavesDaVersao(string versao) => versao switch
    {
        "0.0.59" => [],
        "0.0.60" or SnapshotPublicacaoCanonicalizer.SchemaVersionAtual => ChavesDaVersaoAtual,
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };

    internal static void Escrever(JsonObject produto, ProdutoDaFase origem) =>
        EscreverCongeladas(produto, new(origem.BancaResponsavelChave, origem.BancaResponsavelId, [.. origem.BancasQuePublicam.Select(static banca => new BancaQuePublicaCongelada(banca.Chave, banca.BancaId))]));

    internal static void Escrever(JsonObject produto, ProdutoDaEtapa origem) =>
        EscreverCongeladas(produto, new(origem.BancaResponsavelChave, origem.BancaResponsavelId, [.. origem.BancasQuePublicam.Select(static banca => new BancaQuePublicaCongelada(banca.Chave, banca.BancaId))]));

    internal static BancasCongeladasDaPublicacaoPrevista Ler(LeitorEnvelope leitor, JsonObject produto, string path)
    {
        if (leitor.Falhou || ChavesDaVersao(leitor.SchemaVersion).Length == 0)
        {
            return BancasCongeladasDaPublicacaoPrevista.Nenhuma;
        }

        string? chave = LerChaveOpcional(leitor, produto, path);
        Guid? id = leitor.IdentificadorOpcional(produto, IdDaResponsavel, path);
        List<BancaQuePublicaCongelada> lista = LerLista(leitor, produto, path);
        if (!leitor.Falhou && id is not null && chave is null)
        {
            leitor.Malformado<Guid?>($"{path}.{IdDaResponsavel}", "a identidade da banca responsável não existe sem a chave.");
        }

        return leitor.Falhou ? BancasCongeladasDaPublicacaoPrevista.Nenhuma : new(chave, id, lista);
    }

    private static void EscreverCongeladas(JsonObject produto, BancasCongeladasDaPublicacaoPrevista bancas)
    {
        produto[ChaveDaResponsavel] = bancas.ResponsavelChave;
        produto[IdDaResponsavel] = bancas.ResponsavelId;
        produto[ListaDasQuePublicam] = new JsonArray([.. bancas.QuePublicam.Select(static banca =>
            (JsonNode)new JsonObject { ["chave"] = banca.Chave.Valor, ["id"] = banca.Id })]);
    }

    private static string? LerChaveOpcional(LeitorEnvelope leitor, JsonObject produto, string path)
    {
        string? texto = leitor.TextoOpcionalNaoVazio(produto, ChaveDaResponsavel, path, ChaveLocal.ComprimentoMaximo);

        return texto is null || leitor.Falhou || ChaveLocal.Criar(texto).IsSuccess
            ? texto
            : leitor.Malformado<string?>($"{path}.{ChaveDaResponsavel}", "a chave deve começar por letra minúscula e conter apenas letras minúsculas, números e sublinhados entre palavras, com até 64 caracteres.");
    }

    private static List<BancaQuePublicaCongelada> LerLista(LeitorEnvelope leitor, JsonObject produto, string path)
    {
        JsonArray array = leitor.Array(produto, ListaDasQuePublicam, path);
        List<BancaQuePublicaCongelada> lista = [];
        for (int indice = 0; !leitor.Falhou && indice < array.Count; indice++)
        {
            lista.Add(LerBanca(leitor, leitor.ItemObjeto(array, indice, $"{path}.{ListaDasQuePublicam}"), $"{path}.{ListaDasQuePublicam}[{indice}]"));
        }

        if (!leitor.Falhou)
        {
            ChavesNoEnvelope.ExigirUnicas(leitor, lista.Select(static banca => banca.Chave), $"{path}.{ListaDasQuePublicam}");
        }

        return leitor.Falhou ? [] : lista;
    }

    private static BancaQuePublicaCongelada LerBanca(LeitorEnvelope leitor, JsonObject item, string path)
    {
        leitor.ExigirChaves(item, path, "chave", "id");
        ChaveLocal chave = ChavesNoEnvelope.Ler(leitor, item, path);

        return new(chave, leitor.IdentificadorOpcional(item, "id", path));
    }
}

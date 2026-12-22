namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

internal sealed class DocumentosDaRetificacao
{
    internal const string Variavel = "UNIPLUS_RETIFICACAO_A_PROVAR";
    private static readonly string[] Nomes =
    [
        "psr-2027.configuracao.json", "medicina-2027.configuracao.json", "dados.json",
        "tipos-documento.json", "tipos-ato.json", "tipos-banca.json", "tipos-fase.json", "tipos-etapa.json"
    ];
    private readonly Dictionary<string, byte[]> _arquivos;

    private DocumentosDaRetificacao(Dictionary<string, byte[]> arquivos) => _arquivos = arquivos;

    internal byte[] Obter(string nome) => _arquivos[nome];

    internal static DocumentosDaRetificacao Ler()
    {
        string pasta = Environment.GetEnvironmentVariable(Variavel)
            ?? throw new InvalidOperationException($"Defina {Variavel}.");
        if (string.IsNullOrWhiteSpace(pasta))
            throw new InvalidOperationException($"A pasta informada em {Variavel} está vazia.");
        Dictionary<string, string> somas = LerManifesto(Path.Combine(pasta, "SHA256SUMS"));
        Dictionary<string, byte[]> arquivos = new(StringComparer.Ordinal);
        foreach (string nome in Nomes)
            arquivos.Add(nome, LerArquivo(pasta, nome, somas));
        return new DocumentosDaRetificacao(arquivos);
    }

    private static Dictionary<string, string> LerManifesto(string caminho)
    {
        Dictionary<string, string> somas = new(StringComparer.Ordinal);
        foreach (string linha in File.ReadLines(caminho))
        {
            if (linha.Length < 67 || linha[64] != ' ' || (linha[65] != ' ' && linha[65] != '*') ||
                !linha.AsSpan(0, 64).ToArray().All(Uri.IsHexDigit) || !somas.TryAdd(linha[66..], linha[..64]))
                throw new InvalidDataException("Manifesto de somas inválido.");
        }
        return somas;
    }

    private static byte[] LerArquivo(string pasta, string nome, Dictionary<string, string> somas)
    {
        if (!somas.TryGetValue(nome, out string? soma))
            throw new InvalidDataException($"Arquivo ausente do manifesto: {nome}.");
        byte[] conteudo = File.ReadAllBytes(Path.Combine(pasta, nome));
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(conteudo)), soma, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Soma divergente: {nome}.");
        using JsonDocument documento = JsonDocument.Parse(conteudo);
        JsonValueKind tipo = nome.EndsWith(".configuracao.json", StringComparison.Ordinal) ? JsonValueKind.Object : JsonValueKind.Array;
        if (documento.RootElement.ValueKind != tipo)
            throw new InvalidDataException($"Formato JSON inválido: {nome}.");
        ConferirConteudo(nome, documento.RootElement);
        return conteudo;
    }

    private static void ConferirConteudo(string nome, JsonElement conteudo)
    {
        if (conteudo.ValueKind == JsonValueKind.Array)
        {
            if (conteudo.GetArrayLength() == 0)
                throw new InvalidDataException($"Cadastro JSON vazio: {nome}.");
            return;
        }
        ConferirConfiguracao(nome, conteudo);
    }

    private static void ConferirConfiguracao(string nome, JsonElement conteudo)
    {
        JsonObject configuracao = JsonNode.Parse(conteudo.GetRawText())!.AsObject();
        if (new EsquemaDoDocumentoDaConfiguracao().Avaliar(configuracao).Count != 0)
            throw new InvalidDataException($"Configuração fora do esquema: {nome}.");
        string esperado = nome == "psr-2027.configuracao.json" ? "psr-2027-edital-50" : "medicina-2027-edital-51";
        if (configuracao["identificacao"]?["identificadorLegivel"]?.GetValue<string>() != esperado)
            throw new InvalidDataException($"Identificação inválida: {nome}.");
    }
}

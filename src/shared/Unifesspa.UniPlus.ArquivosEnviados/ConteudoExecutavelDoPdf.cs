namespace Unifesspa.UniPlus.ArquivosEnviados;

using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;

internal static class ConteudoExecutavelDoPdf
{
    private const int MaximoDescomprimido = 10 * 1024 * 1024;
    private const int MaximoDeFluxos = 100;
    private const int MaximoDeTokensNoDicionario = 100_000;
    private const int MaximaProfundidade = 128;
    private static readonly HashSet<string> NomesRecusados = new(StringComparer.Ordinal)
    {
        "JavaScript", "JS", "Launch", "EmbeddedFile", "EmbeddedFiles", "RichMedia", "XFA", "SubmitForm", "ImportData",
    };

    public static bool Contem(byte[] conteudo)
    {
        try
        {
            int total = 0;
            int fluxos = 0;
            return Examinar(conteudo, ref total, ref fluxos);
        }
        catch (Exception erro) when (erro is InvalidDataException or IOException) { return true; }
    }

    private static bool Examinar(byte[] conteudo, ref int total, ref int fluxos)
    {
        LeitorDeSintaxePdf leitor = new(conteudo);
        List<TokenPdf>? dicionario = null;
        List<TokenPdf>? ultimo = null;
        int profundidade = 0;
        while (leitor.Proximo() is { } token)
        {
            if (token.Tipo == "nome" && NomesRecusados.Contains(token.Valor)) { return true; }
            if (!AtualizarDicionario(token, ref profundidade, ref dicionario, ref ultimo)) { return true; }
            if (profundidade != 0 || token.Tipo == ">>") { continue; }
            if (token is { Tipo: "palavra", Valor: "stream" }
                && ExaminarFluxo(leitor, conteudo, ultimo, ref total, ref fluxos)) { return true; }
            ultimo = null;
        }
        return false;
    }

    private static bool AtualizarDicionario(TokenPdf token, ref int profundidade, ref List<TokenPdf>? atual, ref List<TokenPdf>? ultimo)
    {
        if (token.Tipo == "<<")
        {
            if (++profundidade > MaximaProfundidade) { return false; }
            if (profundidade == 1) { atual = new(); ultimo = null; }
        }
        if (profundidade > 0)
        {
            atual!.Add(token);
            if (atual.Count > MaximoDeTokensNoDicionario) { return false; }
        }
        if (token.Tipo == ">>" && profundidade > 0 && --profundidade == 0) { ultimo = atual; }
        return true;
    }

    private static bool ExaminarFluxo(LeitorDeSintaxePdf leitor, byte[] conteudo, List<TokenPdf>? dicionario, ref int total, ref int fluxos)
    {
        (int inicio, int comprimento) = leitor.PularFluxo(LerTamanho(dicionario));
        if (dicionario is null || !TemChave(dicionario, "N") || !TemChave(dicionario, "First")) { return false; }
        if (++fluxos > MaximoDeFluxos || TemChave(dicionario, "DecodeParms")) { return true; }
        if (!TemChave(dicionario, "Filter")) { return ConferirFluxoSemFiltro(conteudo, inicio, comprimento, ref total, ref fluxos); }
        return !FiltroAceito(dicionario) || ConferirFluxo(conteudo, inicio, comprimento, ref total, ref fluxos);
    }

    private static int IndiceDaChave(List<TokenPdf> tokens, string chave)
    {
        int profundidade = 0;
        for (int i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Tipo is "<<" or "[") { profundidade++; }
            else if (tokens[i].Tipo is ">>" or "]") { profundidade--; }
            else if (profundidade == 1 && tokens[i] == new TokenPdf("nome", chave)) { return i; }
        }
        return -1;
    }

    private static bool TemChave(List<TokenPdf> tokens, string chave) => IndiceDaChave(tokens, chave) >= 0;

    private static int? LerTamanho(List<TokenPdf>? tokens)
    {
        if (tokens is null) { return null; }
        int i = IndiceDaChave(tokens, "Length");
        if (i < 0 || i + 1 >= tokens.Count || tokens[i + 1].Tipo != "palavra"
            || !int.TryParse(tokens[i + 1].Valor, NumberStyles.None, CultureInfo.InvariantCulture, out int tamanho)) { return null; }
        if (i + 3 < tokens.Count && tokens[i + 2].Tipo == "palavra" && tokens[i + 3].Valor == "R") { return null; }
        return tamanho;
    }

    private static bool FiltroAceito(List<TokenPdf> tokens)
    {
        if (TemChave(tokens, "DecodeParms")) { return false; }
        int i = IndiceDaChave(tokens, "Filter") + 1;
        if (i == 0 || i >= tokens.Count) { return false; }
        if (tokens[i] == new TokenPdf("nome", "FlateDecode")) { return true; }
        return i + 2 < tokens.Count && tokens[i].Tipo == "[" && tokens[i + 1] == new TokenPdf("nome", "FlateDecode") && tokens[i + 2].Tipo == "]";
    }

    private static bool ConferirFluxoSemFiltro(byte[] conteudo, int inicio, int tamanho, ref int total, ref int fluxos)
    {
        if (tamanho > MaximoDescomprimido - total) { return true; }
        total += tamanho;
        return Examinar(conteudo.AsSpan(inicio, tamanho).ToArray(), ref total, ref fluxos);
    }

    private static bool ConferirFluxo(byte[] conteudo, int inicio, int tamanho, ref int total, ref int fluxos)
    {
        using MemoryStream entrada = new(conteudo, inicio, tamanho, writable: false);
        using ZLibStream descompressor = new(entrada, CompressionMode.Decompress);
        using MemoryStream saida = new();
        byte[] bloco = new byte[8192];
        int lidos;
        while ((lidos = descompressor.Read(bloco)) > 0)
        {
            total += lidos;
            if (total > MaximoDescomprimido) { return true; }
            saida.Write(bloco, 0, lidos);
        }
        byte[] descomprimido = saida.ToArray();
        return !ChecksumValido(conteudo.AsSpan(inicio, tamanho), descomprimido)
            || Examinar(descomprimido, ref total, ref fluxos);
    }
    private static bool ChecksumValido(ReadOnlySpan<byte> fluxo, ReadOnlySpan<byte> dados)
    {
        uint a = 1;
        uint b = 0;
        foreach (byte valor in dados)
        {
            a = (a + valor) % 65521;
            b = (b + a) % 65521;
        }
        uint esperado = (b << 16) | a;
        for (int fim = fluxo.Length; fim >= 4; fim--)
        {
            if (BinaryPrimitives.ReadUInt32BigEndian(fluxo[(fim - 4)..fim]) == esperado) { return true; }
            if (fluxo[fim - 1] is not (0 or 9 or 10 or 12 or 13 or 32)) { break; }
        }
        return false;
    }

}

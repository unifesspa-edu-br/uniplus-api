namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.IO.Compression;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

/// <summary>
/// Os objetos de um PDF com a tabela de referências em stream, lidos do próprio arquivo sem a PdfPig, estejam gravados
/// diretamente ou dentro de um stream de objetos.
/// </summary>
internal sealed class ObjetosDoArquivo
{
    private readonly byte[] _arquivo;
    private readonly byte[][] _entradas;
    private readonly int[] _larguras;

    public ObjetosDoArquivo(byte[] arquivo)
    {
        _arquivo = arquivo;
        LeitorDeValoresDoPdf fim = new(arquivo, arquivo.AsSpan().LastIndexOf("startxref"u8));
        fim.ExigirPalavra("startxref"u8);
        Startxref = fim.LerInteiro();
        ValorDoPdf.StreamDoPdf tabela = (ValorDoPdf.StreamDoPdf)LerNaPosicao(Startxref);
        Trailer = tabela.Dados;
        _larguras = Trailer.InteirosObrigatorios("W");
        _entradas = [.. Descompactar(tabela).Chunk(_larguras.Sum())];
    }

    public int Startxref { get; }

    public ValorDoPdf.Dicionario Trailer { get; }

    public ValorDoPdf Ler(int numero)
    {
        byte[] entrada = _entradas[numero];
        int destino = Inteiro(entrada.AsSpan(_larguras[0], _larguras[1]));

        return EstaEmStream(numero) ? LerNoStream(destino, Inteiro(entrada.AsSpan(_larguras[0] + _larguras[1]))) : LerNaPosicao(destino);
    }

    public bool EstaEmStream(int numero) => _entradas[numero][0] == 2;

    private ValorDoPdf LerNaPosicao(int posicao)
    {
        LeitorDeValoresDoPdf leitor = new(_arquivo, posicao);
        leitor.LerInteiro();
        leitor.LerInteiro();
        leitor.ExigirPalavra("obj"u8);
        ValorDoPdf valor = leitor.LerValor();
        if (valor is not ValorDoPdf.Dicionario dados || !leitor.ConsumirPalavra("stream"u8))
        {
            return valor;
        }

        leitor.ConsumirQuebraDeLinha();
        return new ValorDoPdf.StreamDoPdf(dados, leitor.LerBytes(dados.InteiroObrigatorio("Length")));
    }

    private ValorDoPdf LerNoStream(int numeroDoStream, int ordem)
    {
        ValorDoPdf.StreamDoPdf stream = (ValorDoPdf.StreamDoPdf)Ler(numeroDoStream);
        byte[] conteudo = Descompactar(stream);
        LeitorDeValoresDoPdf posicoes = new(conteudo, 0);
        int[] numerosEPosicoes = [.. Enumerable.Range(0, (ordem + 1) * 2).Select(_ => posicoes.LerInteiro())];

        return new LeitorDeValoresDoPdf(conteudo, stream.Dados.InteiroObrigatorio("First") + numerosEPosicoes[^1]).LerValor();
    }

    private static int Inteiro(ReadOnlySpan<byte> bytes)
    {
        int inteiro = 0;
        foreach (byte parte in bytes)
        {
            inteiro = (inteiro << 8) | parte;
        }

        return inteiro;
    }

    private static byte[] Descompactar(ValorDoPdf.StreamDoPdf stream)
    {
        using MemoryStream origem = new(stream.Conteudo.ToArray());
        using ZLibStream leitura = new(origem, CompressionMode.Decompress);
        using MemoryStream destino = new();
        leitura.CopyTo(destino);

        return destino.ToArray();
    }
}

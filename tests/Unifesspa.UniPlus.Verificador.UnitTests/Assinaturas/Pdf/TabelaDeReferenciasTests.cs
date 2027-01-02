namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;
using Unifesspa.UniPlus.Verificador.Pdf;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf.ConferenciaDaLeitura;

/// <summary>A tabela de cada forma, sozinha na revisão, e a correspondência dela com os objetos e com a revisão anterior.</summary>
public sealed class TabelaDeReferenciasTests
{
    [Theory(DisplayName = "A tabela que não declara todos os objetos nos lugares deles é recusada")]
    [InlineData(nameof(FormaDasTabelas.SoClassica))]
    [InlineData(nameof(FormaDasTabelas.SoStream))]
    public void EntradaQueNaoCorresponde_ERecusada(string forma)
    {
        RecusarMudada(static entrada => entrada with { Destino = entrada.Destino + 1 });
        RecusarMudada(static entrada => entrada with { Tipo = 0, Destino = 0 });
        Recusar(10, null);
        Recusar(8, new EntradaEscrita(1, 9, 0));

        void Recusar(int numero, EntradaEscrita? entrada) => DeveSerRecusadaPelaAlteracao(revisao =>
            revisao.Com(Enum.Parse<FormaDasTabelas>(forma)).ComEntradaNaClassica(numero, entrada).ComEntradaNoStream(numero, entrada));

        void RecusarMudada(Func<EntradaEscrita, EntradaEscrita> mudanca) => DeveSerRecusadaPelaAlteracao(revisao =>
            revisao.Com(Enum.Parse<FormaDasTabelas>(forma)).ComEntradaMudadaNaClassica(10, mudanca).ComEntradaMudadaNoStream(10, mudanca));
    }

    [Fact(DisplayName = "O objeto em uso tem geração zero na tabela")]
    public void EntradaComOutraGeracao_ERecusada()
    {
        DeveSerRecusadaPelaAlteracao(static revisao =>
            revisao.Com(FormaDasTabelas.SoClassica).ComEntradaMudadaNaClassica(10, static entrada => entrada with { Geracao = 1 }));
        DeveSerRecusadaPelaAlteracao(static revisao => revisao.Com(FormaDasTabelas.SoStream).ComLarguras(1, 3, 1)
            .ComEntradaMudadaNoStream(10, static entrada => entrada with { Geracao = 1 }));
    }

    [Theory(DisplayName = "O objeto zero pode faltar ou ter qualquer geração")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(65_535)]
    [InlineData(null)]
    public void ObjetoZeroLivre_EAceito(int? geracao) => DeveSerLida(revisao =>
        revisao.Com(FormaDasTabelas.SoClassica).ComEntradaNaClassica(0, geracao is { } g ? new EntradaEscrita(0, 0, g) : null));

    [Theory(DisplayName = "O objeto zero é livre, e o próximo livre depois dele é ele mesmo")]
    [InlineData(1, 0)]
    [InlineData(0, 5)]
    public void ObjetoZeroForaDaRegra_ERecusado(int tipo, int destino)
    {
        EntradaEscrita zero = new(tipo, destino, 0);

        DeveSerRecusadaPelaAlteracao(revisao => revisao.Com(FormaDasTabelas.SoClassica).ComEntradaNaClassica(0, zero));
        DeveSerRecusadaPelaAlteracao(revisao => revisao.Com(FormaDasTabelas.SoStream).ComEntradaNoStream(0, zero));
    }

    [Fact(DisplayName = "O stream de referências sozinho pode não declarar a si mesmo")]
    public void StreamQueNaoDeclaraASiMesmo_EAceito() => DeveSerLida(static revisao =>
        revisao.Com(FormaDasTabelas.SoStream).ComEntradaNoStream(revisao.NumeroDoStream, null));

    [Fact(DisplayName = "O Size é maior que o número do stream de referências, ainda que ele não declare a si mesmo")]
    public void SizeQueNaoAlcancaOStream_ERecusado() => DeveSerRecusadaPelaAlteracao(static revisao =>
        revisao.Com(FormaDasTabelas.SoStream).ComEntradaNoStream(revisao.NumeroDoStream, null)
            .ComValorNoStream("Size", $"{revisao.NumeroDoStream}"));

    [Theory(DisplayName = "A revisão que não parte do fim da anterior é recusada")]
    [InlineData("Prev", "10")]
    [InlineData("Root", "3 0 R")]
    [InlineData("Root", "1 1 R")]
    [InlineData("Info", "3 0 R")]
    [InlineData("Info", null)]
    [InlineData("ID", "[<FFFF><A1B2>]")]
    [InlineData("ID", null)]
    [InlineData("Size", "14")]
    public void ValorDiferenteDoAnterior_ERecusado(string chave, string? valor)
    {
        DeveSerRecusadaPelaAlteracao(revisao => revisao.Com(FormaDasTabelas.AsDuas).ComValor(chave, valor));
        DeveSerRecusadaPelaAlteracao(revisao => revisao.Com(FormaDasTabelas.SoStream).ComValorNoStream(chave, valor));
    }

    [Theory(DisplayName = "O fim do PDF gerado declara o que a primeira revisão recebe como partida, com e sem Info e ID")]
    [InlineData(true)]
    [InlineData(false)]
    public void FimDoGerado_DeclaraAPartida(bool comInfoEId)
    {
        PdfAssinadoBuilder pdf = new(comInfoEId: comInfoEId);
        byte[] escrito = pdf.Build();
        int depoisDaPalavra = escrito.AsSpan().LastIndexOf("trailer"u8) + "trailer".Length;

        ValorDoPdf trailer = new LeitorDeValoresDoPdf(escrito, depoisDaPalavra).LerValor();

        DadosDoTrailer.De((ValorDoPdf.Dicionario)trailer).Should().Be(pdf.Partida.Trailer);
    }

    [Fact(DisplayName = "O PDF que não tinha Info nem ID continua sem eles")]
    public void SemInfoNemId_ContinuaSem()
    {
        PdfAssinadoBuilder SemInfoNemId() => new(comInfoEId: false);

        SemInfoNemId().ComRevisao().Ler().DeveTerLido(1);
        SemInfoNemId().ComRevisao(static r => r.ComValor("Info", "2 0 R")).Ler().DeveRecusarPelaAlteracao(1);
        SemInfoNemId().ComRevisao(static r => r.ComValor("ID", "[<A1B2><A1B2>]")).Ler().DeveRecusarPelaAlteracao(1);
    }

    [Fact(DisplayName = "O Size não diminui de uma revisão para outra, ainda que ela só redefina objetos")]
    public void SizeMenorQueOAnterior_ERecusado()
    {
        Action<RevisaoEscritaBuilder> Redefinindo(string size) => revisao =>
            revisao.Com(FormaDasTabelas.SoClassica).SemObjetos().ComObjeto(1, "<</Type/Catalog>>").ComValorNaClassica("Size", size);

        DeveSerLida(Redefinindo("10"));
        DeveSerRecusadaPelaAlteracao(Redefinindo("9"));
    }

    [Theory(DisplayName = "O trailer clássico só tem as chaves previstas, com valores do tipo delas")]
    [InlineData("XRefStm", "9")]
    [InlineData("Encrypt", "5 0 R")]
    [InlineData("Prev", null)]
    [InlineData("Prev", "1 0 R")]
    [InlineData("Size", null)]
    [InlineData("Root", null)]
    [InlineData("Root", "<<>>")]
    [InlineData("Info", "null")]
    [InlineData("ID", "[<A1B2>]")]
    [InlineData("ID", "[1 2]")]
    public void TrailerForaDaForma_ERecusado(string chave, string? valor) =>
        DeveSerRecusadaPelaForma(revisao => revisao.Com(FormaDasTabelas.SoClassica).ComValorNaClassica(chave, valor));

    [Fact(DisplayName = "Depois da palavra trailer vem um dicionário")]
    public void TrailerSemDicionario_ERecusado() => DeveSerRecusadaPelaForma(static revisao =>
        revisao.Com(FormaDasTabelas.SoClassica).ComTexto(LugarNaRevisao.AntesDoTrailer, "trailer\n1\n"));

    [Theory(DisplayName = "A linha da tabela clássica pode terminar das três formas previstas")]
    [InlineData(" \n")]
    [InlineData(" \r")]
    [InlineData("\r\n")]
    public void FimDaLinhaPrevisto_EAceito(string fim) =>
        DeveSerLida(revisao => revisao.Com(FormaDasTabelas.SoClassica).ComLinhaDaClassica(linha => linha[..18] + fim));

    [Theory(DisplayName = "A linha da tabela clássica fora da forma é recusada")]
    [InlineData(0, '+')]
    [InlineData(9, '\0')]
    [InlineData(10, '-')]
    [InlineData(11, '+')]
    [InlineData(15, '\0')]
    [InlineData(16, '-')]
    [InlineData(17, 'x')]
    [InlineData(18, 'x')]
    [InlineData(19, ' ')]
    public void LinhaForaDaForma_ERecusada(int posicao, char caractere) => DeveSerRecusadaPelaForma(revisao =>
        revisao.Com(FormaDasTabelas.SoClassica)
            .ComLinhaDaClassica(linha => $"{linha[..posicao]}{caractere}{linha[(posicao + 1)..]}"));

    [Fact(DisplayName = "O mesmo objeto não é declarado duas vezes na tabela clássica")]
    public void ObjetoDeclaradoDuasVezesNaClassica_ERecusado() => DeveSerRecusadaPelaForma(static revisao =>
        revisao.Com(FormaDasTabelas.SoClassica).ComTexto(LugarNaRevisao.AntesDoTrailer, "0 1\n0000000000 65535 f \n"));

    [Theory(DisplayName = "As larguras previstas no stream são aceitas")]
    [InlineData(1, 2, 0)]
    [InlineData(1, 4, 2)]
    public void LargurasPrevistas_SaoAceitas(params int[] larguras) => DeveSerLida(revisao =>
        revisao.Com(FormaDasTabelas.SoStream).SemObjetos().ComObjeto(10, "1").ComLarguras(larguras));

    [Theory(DisplayName = "As larguras não previstas no stream são recusadas")]
    [InlineData(0, 3, 0)]
    [InlineData(2, 3, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 5, 0)]
    [InlineData(1, 3, 3)]
    [InlineData(1, 3)]
    [InlineData(1, 3, 0, 0)]
    public void LargurasNaoPrevistas_SaoRecusadas(params int[] larguras) =>
        DeveSerRecusadaPelaForma(revisao => revisao.Com(FormaDasTabelas.SoStream).ComLarguras(larguras));

    [Theory(DisplayName = "O dicionário do stream só tem as chaves previstas, com os valores previstos")]
    [InlineData("DecodeParms", "<</Predictor 1>>")]
    [InlineData("Extends", "1 0 R")]
    [InlineData("Filter", null)]
    [InlineData("Filter", "/LZWDecode")]
    [InlineData("Filter", "[/FlateDecode]")]
    [InlineData("Type", "/XRefs")]
    [InlineData("Index", "[1 1 3 1 10 5 99]")]
    [InlineData("Index", "null")]
    [InlineData("Index", "[1 1 3 1 10 2 11 3]")]
    [InlineData("Index", "[2147483647 2]")]
    [InlineData("Prev", null)]
    public void DicionarioDoStreamForaDaForma_ERecusado(string chave, string? valor) =>
        DeveSerRecusadaPelaForma(revisao => revisao.Com(FormaDasTabelas.SoStream).ComValorNoStream(chave, valor));

    [Theory(DisplayName = "A entrada de objeto guardado dentro de um stream, ou de tipo desconhecido, é recusada")]
    [InlineData(2)]
    [InlineData(3)]
    public void EntradaDeOutroTipo_ERecusada(int tipo) => DeveSerRecusadaPelaForma(revisao =>
        revisao.Com(FormaDasTabelas.SoStream).ComEntradaMudadaNoStream(10, entrada => entrada with { Tipo = tipo }));

    [Fact(DisplayName = "Sem Index, o stream declara todos os números, do zero até o Size")]
    public void SemIndex_DeclaraTodosOsNumeros()
    {
        PdfAssinadoBuilder pdf = new PdfAssinadoBuilder().ComRevisao(static revisao =>
        {
            revisao.Com(FormaDasTabelas.SoStream).SemObjetos().ComValorNoStream("Index", null);
            revisao.ComEntradaNoStream(0, new EntradaEscrita(0, 0, 0));
            Enumerable.Range(1, 9).ToList().ForEach(numero => revisao.ComObjeto(numero, "null"));
        });

        pdf.Ler().DeveTerLido(1);
    }

    [Fact(DisplayName = "O conteúdo descompactado tem exatamente o tamanho das entradas declaradas")]
    public void TamanhoDescompactadoDiferente_ERecusado()
    {
        DeveSerRecusadaPelaForma(static r => r.Com(FormaDasTabelas.SoStream).ComConteudoDoStream(static bytes => [.. bytes, 0]));
        DeveSerRecusadaPelaForma(static r => r.Com(FormaDasTabelas.SoStream).ComConteudoDoStream(static bytes => bytes[..^1]));
    }

    [Theory(DisplayName = "Os dados compactados que acabam antes do fim deles são recusados")]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(5)]
    public void DadosCompactadosSemOFim_SaoRecusados(int bytesQueFaltam) => DeveSerRecusadaPelaForma(revisao =>
        revisao.Com(FormaDasTabelas.SoStream).ComStreamCompactado(bytes => bytes[..^bytesQueFaltam]));

    [Fact(DisplayName = "A sobra depois do fim dos dados compactados, dentro do Length, é aceita e não altera a tabela")]
    public void SobraDepoisDosDadosCompactados_EAceita()
    {
        RevisaoDoPdf Ler(params byte[] sobra) => new PdfAssinadoBuilder()
            .ComRevisao(revisao => revisao.Com(FormaDasTabelas.SoStream).ComStreamCompactado(bytes => [.. bytes, .. sobra]))
            .Ler().Revisoes.Should().ContainSingle().Subject;

        RevisaoDoPdf comSobra = Ler("sobra"u8.ToArray());

        comSobra.Tabelas[0].Trailer.Should().Be(Ler().Tabelas[0].Trailer);
        comSobra.Tabelas[0].CorrespondeA(comSobra.Objetos, new PdfAssinadoBuilder().Partida).Should().BeTrue();
    }

    [Fact(DisplayName = "A leitura do conteúdo descompactado para no primeiro byte a mais")]
    public void ConteudoMuitoMaior_NaoELidoInteiro()
    {
        byte[] arquivo = new PdfAssinadoBuilder().ComRevisao(static revisao =>
            revisao.Com(FormaDasTabelas.SoStream).ComConteudoDoStream(static bytes => [.. bytes, .. new byte[8_000_000]])).Build();
        PdfAssinadoBuilder gerado = new();
        long antes = GC.GetAllocatedBytesForCurrentThread();

        LeitorDasRevisoes.Ler(arquivo, gerado.TamanhoDoGerado, gerado.Partida, 1).DeveRecusarPelaForma(1);

        (GC.GetAllocatedBytesForCurrentThread() - antes).Should().BeLessThan(4_000_000);
    }

    [Fact(DisplayName = "O conteúdo que não se descompacta é recusado, com o tipo da exceção no resultado")]
    public void ConteudoQueNaoSeDescompacta_ERecusado() => new PdfAssinadoBuilder()
        .ComRevisao(static revisao => revisao.Com(FormaDasTabelas.SoStream).ComStreamCompactado(static _ => "nada"u8.ToArray()))
        .Ler().DeveRecusarPelaForma(1, nameof(InvalidDataException));

    [Fact(DisplayName = "O stream de referências pode declarar 64 objetos, e não 65")]
    public void EntradasDoStream_VaoAte64()
    {
        DeveSerLida(static revisao => ComEntradas(revisao, 64));
        DeveSerRecusadaPelaForma(static revisao => ComEntradas(revisao, 65));

        static void ComEntradas(RevisaoEscritaBuilder revisao, int quantidade)
        {
            revisao.Com(FormaDasTabelas.SoStream).SemObjetos();
            Enumerable.Range(10, quantidade - 1).ToList().ForEach(numero => revisao.ComObjeto(numero, "null"));
        }
    }

    [Fact(DisplayName = "O stream de referências compactado pode ter 64 KB, e não um byte a mais")]
    public void StreamCompactado_VaiAte64KB()
    {
        const int Limite = 64 * 1024;

        DeveSerLida(static revisao => ComTamanho(revisao, Limite));
        DeveSerRecusadaPelaForma(static revisao => ComTamanho(revisao, Limite + 1));

        static void ComTamanho(RevisaoEscritaBuilder revisao, int tamanho) => revisao.Com(FormaDasTabelas.SoStream)
            .ComStreamCompactado(bytes => [.. bytes, .. new byte[tamanho - bytes.Length]]);
    }
}

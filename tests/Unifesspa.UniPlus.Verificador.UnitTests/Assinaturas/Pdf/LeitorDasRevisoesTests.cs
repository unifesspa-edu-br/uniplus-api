namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using System.Buffers;
using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;
using Unifesspa.UniPlus.Verificador.Pdf;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf.ConferenciaDaLeitura;

public sealed class LeitorDasRevisoesTests
{
    private const int DoisMegabytes = 2 * 1024 * 1024;

    [Fact(DisplayName = "A revisão com a forma medida em arquivos assinados entrega objetos, tabelas e posições")]
    public void FormaMedida_ELida()
    {
        PdfAssinadoBuilder pdf = new PdfAssinadoBuilder().ComRevisao();
        string escrito = Encoding.Latin1.GetString(pdf.Build());

        RevisaoDoPdf revisao = pdf.Ler().Revisoes.Should().ContainSingle().Subject;

        revisao.Objetos.Select(static objeto => objeto.Numero).Should().Equal(1, 3, 10, 11, 12, 13, 14);
        revisao.Objetos.Should().OnlyContain(objeto =>
            escrito.IndexOf($"\n{objeto.Numero} 0 obj", pdf.TamanhoDoGerado - 1, StringComparison.Ordinal) == objeto.Inicio - 1);
        revisao.Tabelas.Should().HaveCount(2);
        escrito[revisao.Startxref..].Should().StartWith("xref\n");
        revisao.EstadoFinal.Should().Be(new EstadoDePartida(revisao.Startxref, pdf.Partida.Trailer with { Size = 15 }));
        (revisao.Inicio, revisao.DepoisDoEof, revisao.Fim).Should().Be((pdf.TamanhoDoGerado, escrito.Length - 1, escrito.Length));
    }

    [Fact(DisplayName = "O conteúdo dos objetos é entregue como está no arquivo")]
    public void ConteudoDosObjetos_EEntregue()
    {
        IReadOnlyList<ObjetoDoPdf> objetos = new PdfAssinadoBuilder().ComRevisao().Ler().Revisoes[0].Objetos;

        objetos[3].Valor.Should().BeOfType<ValorDoPdf.Dicionario>()
            .Which.Obrigatorio<ValorDoPdf.Texto>("Contents").Bytes.Length.Should().Be(16_384);
        objetos[5].Valor.Should().BeOfType<ValorDoPdf.StreamDoPdf>().Which.Conteudo.ToArray().Should().Equal("RGB"u8.ToArray());
    }

    [Theory(DisplayName = "Uma, duas e três revisões seguidas são lidas em cada forma de tabela")]
    [InlineData(1, nameof(FormaDasTabelas.AsDuas))]
    [InlineData(2, nameof(FormaDasTabelas.AsDuas))]
    [InlineData(3, nameof(FormaDasTabelas.AsDuas))]
    [InlineData(1, nameof(FormaDasTabelas.SoClassica))]
    [InlineData(2, nameof(FormaDasTabelas.SoClassica))]
    [InlineData(3, nameof(FormaDasTabelas.SoClassica))]
    [InlineData(1, nameof(FormaDasTabelas.SoStream))]
    [InlineData(2, nameof(FormaDasTabelas.SoStream))]
    [InlineData(3, nameof(FormaDasTabelas.SoStream))]
    public void RevisoesSeguidas_SaoLidas(int quantidade, string forma)
    {
        PdfAssinadoBuilder pdf = new();
        for (int i = 0; i < quantidade; i++)
        {
            pdf.ComRevisao(revisao => revisao.Com(Enum.Parse<FormaDasTabelas>(forma)));
        }

        pdf.Ler().DeveTerLido(quantidade);
    }

    [Fact(DisplayName = "A forma da tabela pode mudar de uma revisão para outra")]
    public void TrocaDeForma_EAceita() => new PdfAssinadoBuilder()
        .ComRevisao(static revisao => revisao.Com(FormaDasTabelas.SoClassica))
        .ComRevisao(static revisao => revisao.Com(FormaDasTabelas.SoStream))
        .ComRevisao(static revisao => revisao.Com(FormaDasTabelas.AsDuas))
        .ComRevisao(static revisao => revisao.Com(FormaDasTabelas.SoClassica))
        .Ler().DeveTerLido(4);

    [Fact(DisplayName = "Quando há as duas tabelas, o startxref pode apontar para qualquer uma, e a revisão seguinte parte dela")]
    public void StartxrefNoStream_EAceito() => new PdfAssinadoBuilder()
        .ComRevisao(static revisao => revisao.ComStartxrefNoStream()).ComRevisao().Ler().DeveTerLido(2);

    [Fact(DisplayName = "O startxref aponta para uma tabela da própria revisão")]
    public void StartxrefForaDaRevisao_ERecusado() => DeveSerRecusadaPelaForma(static revisao => revisao.ComStartxref(9));

    [Fact(DisplayName = "A revisão sem tabela é recusada")]
    public void SemTabela_ERecusada() => DeveSerRecusadaPelaForma(static revisao => revisao.Com(FormaDasTabelas.Nenhuma));

    [Theory(DisplayName = "O PDF gerado pode terminar com ou sem quebra de linha depois do %%EOF")]
    [InlineData("\n", "")]
    [InlineData("\r\n", "\n")]
    [InlineData("", "\n")]
    [InlineData("", "")]
    public void FimDoPdfGerado_ComOuSemQuebraDeLinha(string fimDoGerado, string comecoDaRevisao)
    {
        PdfAssinadoBuilder pdf = new PdfAssinadoBuilder(fimDoGerado)
            .ComRevisao(revisao => revisao.ComTexto(LugarNaRevisao.Comeco, comecoDaRevisao));

        pdf.Ler().DeveTerLido(1);
        pdf.Ler().Revisoes[0].Inicio.Should().Be(pdf.TamanhoDoGerado);
    }

    [Fact(DisplayName = "O arquivo sem nada acrescentado não tem revisões")]
    public void NadaAcrescentado_NaoTemRevisoes() => new PdfAssinadoBuilder().Ler().DeveTerLido(0);

    [Theory(DisplayName = "Depois do %%EOF pode haver uma quebra de linha, e a posição antes dela é entregue")]
    [InlineData("", 0)]
    [InlineData("\n", 1)]
    [InlineData("\r", 1)]
    [InlineData("\r\n", 2)]
    public void QuebraDeLinhaDepoisDoEof_EAceita(string fim, int tamanhoDoFim)
    {
        PdfAssinadoBuilder pdf = new PdfAssinadoBuilder().ComRevisao(r => r.ComTexto(LugarNaRevisao.DepoisDoEof, fim));
        RevisaoDoPdf revisao = pdf.Ler().Revisoes.Should().ContainSingle().Subject;

        revisao.Fim.Should().Be(pdf.Build().Length);
        revisao.DepoisDoEof.Should().Be(revisao.Fim - tamanhoDoFim);
    }

    [Theory(DisplayName = "Depois da última quebra de linha não há mais nada")]
    [InlineData("\n")]
    [InlineData(" ")]
    [InlineData("texto")]
    [InlineData("%")]
    public void SobraNoFim_ERecusada(string sobra) =>
        new PdfAssinadoBuilder().ComRevisao().ComTextoNoFim(sobra).Ler().DeveRecusarPelaForma(2);

    [Theory(DisplayName = "A linha do %%EOF não tem mais nada, nem entre uma revisão e outra")]
    [InlineData(" \n")]
    [InlineData("texto\n")]
    [InlineData(" % comentário\n")]
    public void SobraNaLinhaDoEof_ERecusada(string fim) => new PdfAssinadoBuilder()
        .ComRevisao(revisao => revisao.ComTexto(LugarNaRevisao.DepoisDoEof, fim)).ComRevisao().Ler().DeveRecusarPelaForma(1);

    [Fact(DisplayName = "Entre duas revisões há uma quebra de linha")]
    public void RevisoesSemQuebraDeLinhaEntreElas_SaoRecusadas() => new PdfAssinadoBuilder()
        .ComRevisao(static r => r.ComTexto(LugarNaRevisao.DepoisDoEof, string.Empty)).ComRevisao().Ler().DeveRecusarPelaForma(1);

    [Theory(DisplayName = "A revisão termina com o startxref e, numa linha própria, o %%EOF")]
    [InlineData("startxref\n", "")]
    [InlineData("%%EOF\n", "")]
    [InlineData("\n%%EOF", "%%EOF")]
    [InlineData("\n%%EOF", " %%EOF")]
    [InlineData("\n%%EOF", "\n %%EOF")]
    public void FimForaDaForma_ERecusado(string escrito, string troca)
    {
        PdfAssinadoBuilder pdf = new PdfAssinadoBuilder().ComRevisao();
        string texto = Encoding.Latin1.GetString(pdf.Build());
        int posicao = texto.LastIndexOf(escrito, StringComparison.Ordinal);
        byte[] arquivo = Encoding.Latin1.GetBytes(texto[..posicao] + texto[posicao..].Replace(escrito, troca, StringComparison.Ordinal));

        LeitorDasRevisoes.Ler(arquivo, pdf.TamanhoDoGerado, pdf.Partida, 1).DeveRecusarPelaForma(1);
    }

    [Theory(DisplayName = "Entre os elementos só há espaço em branco")]
    [InlineData(nameof(LugarNaRevisao.Comeco))]
    [InlineData(nameof(LugarNaRevisao.DepoisDosObjetos))]
    [InlineData(nameof(LugarNaRevisao.AntesDoTrailer))]
    [InlineData(nameof(LugarNaRevisao.AntesDoStartxref))]
    [InlineData(nameof(LugarNaRevisao.AntesDoEof))]
    public void EntreOsElementos_SoEspacoEmBranco(string nomeDoLugar)
    {
        LugarNaRevisao lugar = Enum.Parse<LugarNaRevisao>(nomeDoLugar);

        DeveSerLida(revisao => revisao.ComTexto(lugar, "\0\t\f \r\n"));
        DeveSerRecusadaPelaForma(revisao => revisao.ComTexto(lugar, "% comentário\n"));
        DeveSerRecusadaPelaForma(revisao => revisao.ComTexto(lugar, "texto\n"));
    }

    [Theory(DisplayName = "O objeto fora da forma é recusado")]
    [InlineData("10 1 obj\n1\nendobj\n")]
    [InlineData("0 0 obj\n1\nendobj\n")]
    [InlineData("+10 0 obj\n1\nendobj\n")]
    [InlineData("10 +0 obj\n1\nendobj\n")]
    [InlineData("10 0 objeto\n1\nendobj\n")]
    [InlineData("10 0 obj\n1\n")]
    [InlineData("10 0 obj\nendobj\n")]
    [InlineData("10 0 obj\n1 2\nendobj\n")]
    [InlineData("10 0 obj\n1 % comentário\nendobj\n")]
    [InlineData("10 0 obj\n[]stream\n\nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<<>>stream\n\nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<</Length 1 0 R>>stream\na\nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<</Length 2>>stream\nabc\nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<</Length 2>>stream\nab \nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<</Length 5>>stream\nabc\nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<</Length 99999999>>stream\nabc\nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<</Length 4>>stream\rabc\nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<</Length 4>>stream abc\nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<</Length 3>>stream\nabc\nendobj\n")]
    [InlineData("10 0 obj\n<</Length 3>>stream\nabc\nendstreamendobj\n")]
    [InlineData("10 0 obj\n<</Type/ObjStm/Length 1>>stream\n \nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<</N 0/First 0/Length 1>>stream\n \nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<</Type 5 0 R/Length 1>>stream\n \nendstream\nendobj\n")]
    [InlineData("10 0 obj\n<</Type null/Length 1>>stream\n \nendstream\nendobj\n")]
    public void ObjetoForaDaForma_ERecusado(string escrito) =>
        DeveSerRecusadaPelaForma(revisao => revisao.ComObjetoEscrito(10, escrito));

    [Theory(DisplayName = "O stream pode não ter Type, ter N ou First sozinho e ter só um espaço antes do endobj")]
    [InlineData("<</Length 1>>stream\na\nendstream")]
    [InlineData("<</N 3/Length 1>>stream\na\nendstream")]
    [InlineData("<</First 3/Length 1>>stream\na\nendstream")]
    [InlineData("<</Type/XObject/Length 1>>stream\na\nendstream")]
    public void StreamPrevisto_EAceito(string escrito) =>
        DeveSerLida(revisao => revisao.ComObjetoEscrito(10, $"10 0 obj\n{escrito} endobj\n"));

    [Fact(DisplayName = "Cada revisão pode ter 10.000 valores, contados os do trailer, e não um a mais")]
    public void ValoresDaRevisao_VaoAteDezMil()
    {
        // O trailer tem oito valores: o dicionário, Size, Prev, Root, Info e o ID com os dois textos.
        const int ItensNoLimite = 10_000 - 8 - 1;
        PdfAssinadoBuilder pdf = new PdfAssinadoBuilder().ComRevisao(ComLista(ItensNoLimite)).ComRevisao(ComLista(ItensNoLimite));

        pdf.Ler().DeveTerLido(2);
        pdf.ComRevisao(ComLista(ItensNoLimite + 1)).Ler().DeveRecusarPelaForma(3);

        static Action<RevisaoEscritaBuilder> ComLista(int itens) => revisao => revisao.Com(FormaDasTabelas.SoClassica)
            .SemObjetos().ComObjeto(10, $"[{string.Concat(Enumerable.Repeat("1 ", itens))}]");
    }

    [Fact(DisplayName = "O mesmo objeto não é gravado duas vezes na revisão")]
    public void ObjetoRepetido_ERecusado() => DeveSerRecusadaPelaForma(static revisao => revisao.ComObjetoRepetido(10));

    [Theory(DisplayName = "O stream de referências é um só e é o último objeto")]
    [InlineData(nameof(FormaDasTabelas.AsDuas))]
    [InlineData(nameof(FormaDasTabelas.SoStream))]
    [InlineData(nameof(FormaDasTabelas.SoClassica))]
    public void StreamDeReferenciasNoMeio_ERecusado(string forma) => DeveSerRecusadaPelaForma(revisao =>
        revisao.Com(Enum.Parse<FormaDasTabelas>(forma)).SemObjetos()
            .ComObjeto(10, "<</Type/XRef/Length 0>>stream\n\nendstream").ComObjeto(11, "null"));

    [Fact(DisplayName = "A revisão pode ter 200 objetos, e não 201")]
    public void Objetos_VaoAte200()
    {
        DeveSerLida(static revisao => ComObjetos(revisao, 200));
        DeveSerRecusadaPelaForma(static revisao => ComObjetos(revisao, 201));

        static void ComObjetos(RevisaoEscritaBuilder revisao, int quantidade)
        {
            revisao.Com(FormaDasTabelas.SoClassica).SemObjetos();
            Enumerable.Range(10, quantidade).ToList().ForEach(numero => revisao.ComObjeto(numero, "null"));
        }
    }

    [Fact(DisplayName = "Cada revisão pode ter 2 MB, contada a quebra de linha do fim, e não um byte a mais")]
    public void TamanhoDaRevisao_VaiAte2MB()
    {
        PdfAssinadoBuilder pdf = new PdfAssinadoBuilder().ComRevisaoDeTamanho(DoisMegabytes).ComRevisaoDeTamanho(DoisMegabytes);

        pdf.Ler().DeveTerLido(2);
        pdf.ComRevisaoDeTamanho(DoisMegabytes + 1).Ler().DeveRecusarPelaForma(3);
    }

    [Fact(DisplayName = "A quebra de linha de dois caracteres cabe inteira nos 2 MB da revisão")]
    public void QuebraDeLinhaNoLimite_ContaInteira()
    {
        PdfAssinadoBuilder ComTamanho(int bytes) => new PdfAssinadoBuilder().ComRevisaoDeTamanho(bytes, "\r\n").ComRevisao();

        ComTamanho(DoisMegabytes).Ler().DeveTerLido(2);
        ComTamanho(DoisMegabytes + 1).Ler().DeveRecusarPelaForma(1);
    }

    [Fact(DisplayName = "A leitura da revisão não passa de 2 MB, ainda que o arquivo continue")]
    public void RevisaoAcimaDoLimite_NaoELidaInteira()
    {
        PdfAssinadoBuilder pdf = new PdfAssinadoBuilder().ComRevisao(static revisao =>
            revisao.ComObjeto(10, $"({new string('a', 8_000_000)})"));
        byte[] arquivo = pdf.Build();
        long antes = GC.GetAllocatedBytesForCurrentThread();

        LeitorDasRevisoes.Ler(arquivo, pdf.TamanhoDoGerado, pdf.Partida, 1).DeveRecusarPelaForma(1);

        (GC.GetAllocatedBytesForCurrentThread() - antes).Should().BeLessThan(8_000_000);
    }

    [Fact(DisplayName = "Com duas revisões além das esperadas, a leitura para na primeira delas, sem recusa")]
    public void RevisoesAMais_ParamALeitura()
    {
        PdfAssinadoBuilder pdf = new PdfAssinadoBuilder().ComRevisao().ComRevisao().ComRevisao().ComRevisao();

        pdf.Ler(assinaturasEsperadas: 2).DeveTerLido(3);
        pdf.ComTextoNoFim("resto que não é lido").Ler(assinaturasEsperadas: 2).DeveTerLido(3);
    }

    [Fact(DisplayName = "A recusa traz a posição da primeira revisão com problema")]
    public void Recusa_TrazAPrimeiraPosicao() => new PdfAssinadoBuilder().ComRevisao()
        .ComRevisao(static revisao => revisao.ComValor("Root", "3 0 R"))
        .ComRevisao(static revisao => revisao.ComStartxref(9))
        .Ler().DeveRecusarPelaAlteracao(2);

    [Theory(DisplayName = "O pedido de cancelamento e a falta de memória não viram recusa")]
    [InlineData(typeof(OperationCanceledException))]
    [InlineData(typeof(OutOfMemoryException))]
    public void CancelamentoEFaltaDeMemoria_Sobem(Type tipo)
    {
        Exception excecao = tipo == typeof(OutOfMemoryException) ? new InsufficientMemoryException() : new OperationCanceledException();
        using ArquivoQueFalha arquivo = new(excecao);

        FluentActions.Invoking(() => LeitorDasRevisoes.Ler(arquivo.Conteudo, 0, new PdfAssinadoBuilder().Partida, 1))
            .Should().Throw<Exception>().Which.Should().BeSameAs(excecao);
    }

    [Fact(DisplayName = "O tamanho do PDF gerado cabe no arquivo, e ao menos uma assinatura é esperada")]
    public void ParametrosForaDaFaixa_Lancam()
    {
        EstadoDePartida partida = new PdfAssinadoBuilder().Partida;

        FluentActions.Invoking(() => LeitorDasRevisoes.Ler(new byte[2], 3, partida, 1)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => LeitorDasRevisoes.Ler(new byte[2], -1, partida, 1)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => LeitorDasRevisoes.Ler(new byte[2], 2, partida, 0)).Should().Throw<ArgumentOutOfRangeException>();
    }

    private sealed class ArquivoQueFalha(Exception excecao) : MemoryManager<byte>
    {
        public ReadOnlyMemory<byte> Conteudo => CreateMemory(100);

        public override Span<byte> GetSpan() => throw excecao;

        public override MemoryHandle Pin(int elementIndex = 0) => throw new NotSupportedException();

        public override void Unpin() => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
        }
    }
}

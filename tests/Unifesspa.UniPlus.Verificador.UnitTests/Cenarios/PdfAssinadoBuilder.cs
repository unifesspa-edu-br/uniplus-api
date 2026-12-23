namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Text;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

/// <summary>Um PDF gerado e as revisões acrescentadas a ele. Cada revisão parte do fim da anterior.</summary>
internal sealed class PdfAssinadoBuilder
{
    private readonly StringBuilder _escrito = new();
    private EstadoDePartida _estado;

    public PdfAssinadoBuilder(string depoisDoEofDoGerado = "\n", bool comInfoEId = true)
    {
        _escrito.Append(Gerado(comInfoEId ? "/Info 2 0 R/ID[<A1B2><A1B2>]" : string.Empty)).Append(depoisDoEofDoGerado);
        TamanhoDoGerado = _escrito.Length;
        _estado = new EstadoDePartida(
            Startxref: 9,
            new DadosDoTrailer(
                Size: 10,
                new ValorDoPdf.Referencia(1, 0),
                comInfoEId ? new ValorDoPdf.Referencia(2, 0) : null,
                comInfoEId ? new ValorDoPdf.Texto(new byte[] { 0xA1, 0xB2 }) : null));
        Partida = _estado;
    }

    public int TamanhoDoGerado { get; }

    public EstadoDePartida Partida { get; }

    public PdfAssinadoBuilder ComRevisao(Action<RevisaoEscritaBuilder>? diferencas = null)
    {
        RevisaoEscritaBuilder revisao = new(_escrito.Length, _estado);
        diferencas?.Invoke(revisao);
        _escrito.Append(revisao.Build());
        _estado = revisao.EstadoFinal;

        return this;
    }

    /// <summary>Acrescenta uma revisão com espaços antes do <c>startxref</c>, até completar o tamanho.</summary>
    public PdfAssinadoBuilder ComRevisaoDeTamanho(int bytes, string depoisDoEof = "\n")
    {
        int semEspacos = new RevisaoEscritaBuilder(_escrito.Length, _estado)
            .ComTexto(LugarNaRevisao.DepoisDoEof, depoisDoEof).Build().Length;

        return ComRevisao(revisao => revisao.ComTexto(LugarNaRevisao.DepoisDoEof, depoisDoEof)
            .ComTexto(LugarNaRevisao.AntesDoStartxref, new string(' ', bytes - semEspacos)));
    }

    public PdfAssinadoBuilder ComTextoNoFim(string texto)
    {
        _escrito.Append(texto);
        return this;
    }

    public byte[] Build() => Encoding.Latin1.GetBytes(_escrito.ToString());

    public ResultadoDaLeituraDasRevisoes Ler(int assinaturasEsperadas = 3) =>
        LeitorDasRevisoes.Ler(Build(), TamanhoDoGerado, Partida, assinaturasEsperadas);

    private static string Gerado(string infoEId) =>
        $"%PDF-1.7\nxref\n0 1\n0000000000 65535 f \ntrailer\n<</Size 10/Root 1 0 R{infoEId}>>\nstartxref\n9\n%%EOF";
}

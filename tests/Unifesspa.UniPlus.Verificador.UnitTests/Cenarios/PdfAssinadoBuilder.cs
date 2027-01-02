namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Text;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;
using Unifesspa.UniPlus.Verificador.Pdf;

/// <summary>Um PDF gerado e as revisões acrescentadas a ele. Cada revisão parte do fim da anterior.</summary>
internal sealed class PdfAssinadoBuilder
{
    private readonly StringBuilder _escrito = new();
    private EstadoDePartida _estado;

    public PdfAssinadoBuilder(string depoisDoEofDoGerado = "\n", bool comInfoEId = true)
    {
        PdfGeradoBuilder montado = comInfoEId ? new PdfGeradoBuilder() : new PdfGeradoBuilder().ComFinal("/Root 1 0 R");
        string gerado = Encoding.Latin1.GetString(montado.Build());
        _escrito.Append(gerado.TrimEnd()).Append(depoisDoEofDoGerado);
        TamanhoDoGerado = _escrito.Length;
        _estado = new EstadoDePartida(
            Startxref: gerado.IndexOf("xref", StringComparison.Ordinal),
            new DadosDoTrailer(
                Size: 10,
                new ValorDoPdf.Referencia(1, 0),
                comInfoEId ? new ValorDoPdf.Referencia(2, 0) : null,
                comInfoEId ? new ValorDoPdf.Texto(new byte[] { 0xA1, 0xB2 }) : null));
        Partida = _estado;
    }

    /// <summary>Parte de um PDF gerado inteiro, com o que o fim dele declara.</summary>
    public PdfAssinadoBuilder(byte[] gerado, EstadoDePartida partida)
    {
        _escrito.Append(Encoding.Latin1.GetString(gerado));
        TamanhoDoGerado = gerado.Length;
        _estado = partida;
        Partida = partida;
    }

    public int TamanhoDoGerado { get; }

    public EstadoDePartida Partida { get; }

    public int Tamanho => _escrito.Length;

    /// <param name="diferencas">O que muda na revisão.</param>
    /// <param name="acabamento">Troca, na revisão já escrita, o que depende das posições, sem mudar o tamanho dela.</param>
    public PdfAssinadoBuilder ComRevisao(
        Action<RevisaoEscritaBuilder>? diferencas = null, Func<string, string>? acabamento = null)
    {
        RevisaoEscritaBuilder revisao = new(_escrito.Length, _estado);
        diferencas?.Invoke(revisao);
        string escrita = revisao.Build();
        _escrito.Append(acabamento?.Invoke(escrita) ?? escrita);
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
}

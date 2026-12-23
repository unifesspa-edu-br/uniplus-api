namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf.ConferenciaDaLeitura;

/// <summary>A revisão que traz as duas tabelas: elas declaram o mesmo, salvo as diferenças aceitas.</summary>
public sealed class ComparacaoDasDuasTabelasTests
{
    [Fact(DisplayName = "O objeto zero pode estar em uma das tabelas e faltar na outra")]
    public void ObjetoZeroEmUmaSo_EAceito()
    {
        DeveSerLida(static r => r.ComEntradaNaClassica(0, new EntradaEscrita(0, 0, 65_535)));
        DeveSerLida(static r => r.ComEntradaNaClassica(0, null).ComEntradaNoStream(0, new EntradaEscrita(0, 0, 0)));
    }

    [Fact(DisplayName = "O objeto zero pode ter gerações diferentes nas duas tabelas")]
    public void ObjetoZeroComGeracoesDiferentes_EAceito() => DeveSerLida(static revisao =>
        revisao.ComEntradaNaClassica(0, new EntradaEscrita(0, 0, 65_535))
            .ComLarguras(1, 3, 1).ComEntradaNoStream(0, new EntradaEscrita(0, 0, 0)));

    [Fact(DisplayName = "O próximo objeto livre é o zero nas duas tabelas")]
    public void OutroProximoLivre_ERecusado()
    {
        DeveSerRecusadaPelaAlteracao(static r => r.ComEntradaNaClassica(0, new EntradaEscrita(0, 5, 65_535)));
        DeveSerRecusadaPelaAlteracao(static r => r.ComEntradaNoStream(0, new EntradaEscrita(0, 5, 0)));
    }

    [Fact(DisplayName = "O stream pode não declarar a si mesmo, mas a clássica o declara")]
    public void EntradaDoProprioStream_EObrigatoriaSoNaClassica()
    {
        DeveSerLida(static revisao => revisao.ComEntradaNoStream(revisao.NumeroDoStream, null));
        DeveSerRecusadaPelaAlteracao(static revisao => revisao.ComEntradaNaClassica(revisao.NumeroDoStream, null));
    }

    [Fact(DisplayName = "As duas tabelas declaram os mesmos objetos, nas mesmas posições")]
    public void EntradasDiferentes_SaoRecusadas()
    {
        DeveSerRecusadaPelaAlteracao(static r => r.ComEntradaMudadaNoStream(10, static e => e with { Destino = e.Destino + 1 }));
        DeveSerRecusadaPelaAlteracao(static r => r.ComEntradaNoStream(10, null));
        DeveSerRecusadaPelaAlteracao(static r => r.ComEntradaNoStream(8, new EntradaEscrita(1, 9, 0)));
        DeveSerRecusadaPelaAlteracao(static r => r.ComEntradaMudadaNoStream(14, static e => e with { Destino = e.Destino + 1 }));
    }

    [Theory(DisplayName = "As duas tabelas têm os mesmos Prev, Root, Info, primeiro ID e Size")]
    [InlineData("Prev", "10")]
    [InlineData("Root", "3 0 R")]
    [InlineData("Info", "3 0 R")]
    [InlineData("Info", null)]
    [InlineData("ID", "[<FFFF><A1B2>]")]
    [InlineData("Size", "14")]
    [InlineData("Size", "16")]
    public void ValorDiferenteNoStream_ERecusado(string chave, string? valor) =>
        DeveSerRecusadaPelaAlteracao(revisao => revisao.ComValorNoStream(chave, valor));

    [Fact(DisplayName = "O segundo ID pode ser diferente nas duas tabelas")]
    public void SegundoIdDiferente_EAceito() =>
        DeveSerLida(static revisao => revisao.ComValorNoStream("ID", "[<A1B2><FFFF>]"));
}

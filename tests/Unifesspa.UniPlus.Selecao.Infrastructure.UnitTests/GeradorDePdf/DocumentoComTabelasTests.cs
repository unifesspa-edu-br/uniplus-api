namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DocumentoComTabelasTests
{
    public static TheoryData<string> TextosEmBranco => ["", "  ", "\n\t", "\u0007", "\u202E", "\u200B"];

    [Theory]
    [MemberData(nameof(TextosEmBranco))]
    public void Documento_TituloEmBranco_Recusa(string titulo) =>
        FluentActions.Invoking(() => new DocumentoComTabelas(titulo, OrientacaoDaPagina.EmPe, [], DocumentosDeTeste.Assinantes)).Should().Throw<ArgumentException>();

    [Theory]
    [MemberData(nameof(TextosEmBranco))]
    public void Secao_TituloEmBranco_Recusa(string titulo) =>
        FluentActions.Invoking(() => new SecaoDoDocumento(titulo, [])).Should().Throw<ArgumentException>();

    [Theory]
    [MemberData(nameof(TextosEmBranco))]
    public void Tabela_LegendaEmBranco_Recusa(string legenda) =>
        FluentActions.Invoking(() => new TabelaDoDocumento(legenda, ["Nome"], [])).Should().Throw<ArgumentException>();

    [Theory]
    [MemberData(nameof(TextosEmBranco))]
    public void Tabela_CabecalhoEmBranco_Recusa(string cabecalho) =>
        FluentActions.Invoking(() => new TabelaDoDocumento("Lista", ["Nome", cabecalho], []))
            .Should().Throw<ArgumentException>();

    [Theory]
    [MemberData(nameof(TextosEmBranco))]
    public void Tabela_CelulaEmBranco_Recusa(string celula) =>
        FluentActions.Invoking(() => new TabelaDoDocumento("Lista", ["Nome"], [[celula]]))
            .Should().Throw<ArgumentException>();

    [Theory]
    [MemberData(nameof(TextosEmBranco))]
    public void Assinantes_TextoEmBranco_Recusa(string texto)
    {
        FluentActions.Invoking(() => new AssinantesDoDocumento(texto, ["Betina"])).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => new AssinantesDoDocumento("Marabá/PA", ["Betina", texto])).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Assinantes_SemNinguem_Recusa() =>
        FluentActions.Invoking(() => new AssinantesDoDocumento("Marabá/PA", [])).Should().Throw<ArgumentException>();

    [Fact]
    public void Tabela_SemCabecalho_Recusa() =>
        FluentActions.Invoking(() => new TabelaDoDocumento("Lista", [], [])).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Tabela_LinhaComNumeroDeCelulasDiferenteDoCabecalho_RecusaSemMostrarOConteudo(int celulas)
    {
        string[] linha = [.. Enumerable.Repeat(PersonasDeTeste.NomeKevinCarvalho, celulas)];

        FluentActions.Invoking(() => new TabelaDoDocumento("Lista", ["Número", "Nome"], [linha]))
            .Should().Throw<ArgumentException>()
            .Which.ToString().Should().NotContain(PersonasDeTeste.NomeKevinCarvalho);
    }

    [Fact]
    public void Tabela_SemLinhas_EhAceita() => new TabelaDoDocumento("Lista", ["Nome"], []).Linhas.Should().BeEmpty();

    [Fact]
    public void Tabela_ListaAlteradaDepoisDeMontada_NaoMuda()
    {
        string[] linha = ["Kevin"];
        TabelaDoDocumento tabela = new("Lista", ["Nome"], [linha]);

        linha[0] = string.Empty;

        tabela.Linhas[0].Should().Equal("Kevin");
    }

    [Fact]
    public void ToString_DeCadaParteDoDocumento_MostraSoQuantidades()
    {
        DocumentoComTabelas documento = DocumentosDeTeste.Resultado();

        documento.ToString().Should().Be("DocumentoComTabelas com 1 seção(ões)");
        documento.Assinantes.ToString().Should().Be("AssinantesDoDocumento com 2 nome(s)");
        documento.Secoes[0].ToString().Should().Be("SecaoDoDocumento com 1 tabela(s)");
        documento.Secoes[0].Tabelas[0].ToString().Should().Be("TabelaDoDocumento com 3 coluna(s) e 2 linha(s)");
    }

    [Fact]
    public void Falha_DeCadaMotivo_TemMensagemPropria()
    {
        FalhaNaGeracaoDoPdfException[] falhas =
            [.. Enum.GetValues<MotivoDaFalhaNaGeracaoDoPdf>().Select(motivo => new FalhaNaGeracaoDoPdfException(motivo, null))];

        falhas.Select(falha => falha.Motivo).Should().Equal(Enum.GetValues<MotivoDaFalhaNaGeracaoDoPdf>());
        falhas.Select(falha => falha.Message).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Falha_MotivoDesconhecido_Recusa() =>
        FluentActions.Invoking(() => new FalhaNaGeracaoDoPdfException((MotivoDaFalhaNaGeracaoDoPdf)99, null))
            .Should().Throw<ArgumentOutOfRangeException>();
}

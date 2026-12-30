namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using static ArquivosDeAnexoDeTeste;

/// <summary>As tabelas do anexo com a lista de espera de cada curso.</summary>
public sealed class TabelasDaListaDeEsperaTests
{
    [Theory(DisplayName = "Os cabeçalhos da lista de espera correspondem à versão do modelo e aos arquivos")]
    [InlineData(true, FormatoDeDocumento.Pdf)]
    [InlineData(false, FormatoDeDocumento.Pdf)]
    [InlineData(true, FormatoDeDocumento.Ods)]
    [InlineData(false, FormatoDeDocumento.Ods)]
    public void Cabecalhos_ListaDeEspera_RetornaColunasDoArquivo(bool publicaNome, FormatoDeDocumento formato)
    {
        FormaDoNomePublico forma = publicaNome ? new NomeCompleto() : new SemNome();
        ColunaDoArquivoDoResultado[] esperadas =
        [
            .. formato == FormatoDeDocumento.Ods ? new[] { new ColunaDoArquivoDoResultado("Curso", false) } : [],
            new("Modalidade", false), new("Colocação", false), new("Número de inscrição", true),
            .. publicaNome ? new[] { new ColunaDoArquivoDoResultado("Nome", true) } : [],
        ];
        IReadOnlyList<ColunaDoArquivoDoResultado> colunas = TabelasDoResultado.Cabecalhos(AnexoDoResultado.ListaDeEspera, formato, forma);
        string[] arquivo = formato == FormatoDeDocumento.Pdf
            ? [.. TabelasDoResultado.Da(Arquivo(Parte("Física", NaListaDeEspera)), Preliminar, forma, Assinantes).Secoes[0].Tabelas[0].Cabecalhos]
            : [.. TabelasDoResultado.Planilha([Parte("Física", NaListaDeEspera).Curso], Preliminar, forma).Colunas.Select(static coluna => coluna.Cabecalho)];

        VersaoDoModeloDoDocumento.DaClassificacao.Should().Be(3);
        colunas.Should().Equal(esperadas);
        colunas.Select(static coluna => coluna.Cabecalho).Should().Equal(arquivo);
    }

    [Fact(DisplayName = "Cada linha traz a modalidade, a colocação, o número de inscrição e o nome")]
    public void Da_ComNome_PreencheAsColunas()
    {
        DocumentoComTabelas documento = TabelasDoResultado.Da(Arquivo(Parte("Física", NaListaDeEspera)), Preliminar, new NomeCompleto(), Assinantes);

        documento.Titulo.Should().Be($"Anexo II – Lista de espera{FimDoTitulo}");
        documento.Orientacao.Should().Be(OrientacaoDaPagina.EmPe);
        documento.Assinantes.Should().BeSameAs(Assinantes);
        TabelaDoDocumento tabela = documento.Secoes.Should().ContainSingle().Which.Tabelas.Should().ContainSingle().Which;
        tabela.Legenda.Should().Be($"Lista de espera do curso {Fisica}");
        tabela.Cabecalhos.Should().Equal("Modalidade", "Colocação", "Número de inscrição", "Nome");
        tabela.Linhas.Should().ContainSingle().Which.Should().Equal("AC — Ampla concorrência", "3", "00000102", "Fernanda Laura Nicole Drumond");
    }

    [Fact(DisplayName = "Sem nome publicado, a coluna do nome não existe")]
    public void Da_SemNome_NaoTemAColuna()
    {
        LinhaDaListaDeEspera semNome = NaListaDeEspera with { Pessoa = new("00000102", Nome: null) };

        TabelaDoDocumento tabela = TabelasDoResultado.Da(Arquivo(Parte("Física", semNome)), Preliminar, new SemNome(), Assinantes).Secoes[0].Tabelas[0];

        tabela.Cabecalhos.Should().Equal("Modalidade", "Colocação", "Número de inscrição");
        tabela.Linhas.Should().ContainSingle().Which.Should().Equal("AC — Ampla concorrência", "3", "00000102");
    }

    [Fact(DisplayName = "No arquivo só com cursos vazios, a coluna do nome depende da forma pública, e não das linhas")]
    public void Da_SoCursosVazios_SegueAFormaDoNome()
    {
        ArquivoDoAnexo<LinhaDaListaDeEspera> vazio = Arquivo(Parte<LinhaDaListaDeEspera>("Física"));

        TabelasDoResultado.Da(vazio, Preliminar, new NomeCompleto(), Assinantes).Secoes[0].Tabelas[0].Linhas.Should().ContainSingle()
            .Which.Should().Equal("Nenhuma inscrição", "Não se aplica", "Não se aplica", "Não se aplica");
        TabelasDoResultado.Da(vazio, Preliminar, new SemNome(), Assinantes).Secoes[0].Tabelas[0].Linhas.Should().ContainSingle()
            .Which.Should().Equal("Nenhuma inscrição", "Não se aplica", "Não se aplica");
    }
}

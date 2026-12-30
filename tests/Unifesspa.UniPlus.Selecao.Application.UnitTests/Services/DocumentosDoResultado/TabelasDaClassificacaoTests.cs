namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using static ArquivosDeAnexoDeTeste;

/// <summary>As tabelas do anexo com a classificação de cada curso.</summary>
public sealed class TabelasDaClassificacaoTests
{
    private const int Motivo = 7;

    [Theory(DisplayName = "Os cabeçalhos da classificação correspondem à versão do modelo e aos arquivos")]
    [InlineData(true, FormatoDeDocumento.Pdf)]
    [InlineData(false, FormatoDeDocumento.Pdf)]
    [InlineData(true, FormatoDeDocumento.Ods)]
    [InlineData(false, FormatoDeDocumento.Ods)]
    public void Cabecalhos_Classificacao_RetornaColunasDoArquivo(bool publicaNome, FormatoDeDocumento formato)
    {
        FormaDoNomePublico forma = publicaNome ? new NomeCompleto() : new SemNome();
        ColunaDoArquivoDoResultado[] esperadas =
        [
            .. formato == FormatoDeDocumento.Ods ? new[] { new ColunaDoArquivoDoResultado("Curso", false) } : [],
            new("Posição", false), new("Número de inscrição", true),
            .. publicaNome ? new[] { new ColunaDoArquivoDoResultado("Nome", true) } : [],
            new("Nota final", false), new("Modalidade da vaga", false), new("Modalidade utilizada", false),
            new("Situação", false), new("Motivo", false),
        ];
        IReadOnlyList<ColunaDoArquivoDoResultado> colunas = TabelasDoResultado.Cabecalhos(AnexoDoResultado.Classificacao, formato, forma);
        string[] arquivo = formato == FormatoDeDocumento.Pdf
            ? [.. TabelasDoResultado.Da(Arquivo(Parte("Física", Classificada)), Preliminar, forma, 2, Assinantes).Secoes[0].Tabelas[0].Cabecalhos]
            : [.. TabelasDoResultado.Planilha([Parte("Física", Classificada).Curso], Preliminar, forma, 2).Colunas.Select(static coluna => coluna.Cabecalho)];

        VersaoDoModeloDoDocumento.DaClassificacao.Should().Be(3);
        colunas.Should().Equal(esperadas);
        colunas.Select(static coluna => coluna.Cabecalho).Should().Equal(arquivo);
    }

    [Theory(DisplayName = "Anexos e formatos sem definição são recusados")]
    [InlineData(AnexoDoResultado.ResultadoDaHabilitacao, FormatoDeDocumento.Pdf)]
    [InlineData((AnexoDoResultado)99, FormatoDeDocumento.Pdf)]
    [InlineData(AnexoDoResultado.Classificacao, FormatoDeDocumento.Docx)]
    [InlineData(AnexoDoResultado.Classificacao, (FormatoDeDocumento)99)]
    public void Cabecalhos_SemDefinicao_Recusa(AnexoDoResultado anexo, FormatoDeDocumento formato) =>
        FluentActions.Invoking(() => TabelasDoResultado.Cabecalhos(anexo, formato, new SemNome())).Should().Throw<ArgumentException>();

    [Fact(DisplayName = "Quem tem vaga sai com a posição, a nota, as duas modalidades e a situação, e sem motivo")]
    public void Da_ComVaga_PreencheAsColunas()
    {
        TabelaDoDocumento tabela = Tabela(Classificada);

        tabela.Cabecalhos.Should().Equal(
            "Posição", "Número de inscrição", "Nome", "Nota final", "Modalidade da vaga", "Modalidade utilizada", "Situação", "Motivo");
        tabela.Linhas.Should().ContainSingle().Which.Should().Equal(
            "1", "00000102", "Fernanda Laura Nicole Drumond", "700,00", "LI_EP — Escola pública", "AC — Ampla concorrência", "Classificado", "Não se aplica");
    }

    [Fact(DisplayName = "Quem foi eliminado sai sem posição, nota nem vaga, com o motivo do parecer e os itens do edital")]
    public void Da_EliminadaEmTodosOsCursos_MostraMotivoEItens() =>
        Tabela(Eliminada(new EliminacaoPorParecer("Não atendeu ao edital", ["5.1", "9.2.1"]))).Linhas.Should().ContainSingle().Which.Should().Equal(
            "Não se aplica", "00000102", "Fernanda Laura Nicole Drumond", "Não se aplica", "Não se aplica", "Não se aplica", "Eliminado",
            "Não atendeu ao edital (itens do edital: 5.1; 9.2.1)");

    [Fact(DisplayName = "O parecer sem itens do edital mostra só o motivo")]
    public void Da_ParecerSemItens_MostraSoOMotivo() =>
        Tabela(Eliminada(new EliminacaoPorParecer("Não atendeu ao edital", []))).Linhas[0][Motivo].Should().Be("Não atendeu ao edital");

    [Fact(DisplayName = "Quem foi eliminado só num curso tem no motivo todas as causas, separadas por ponto e vírgula")]
    public void Da_EliminadaSoNumCurso_MostraAsCausas() =>
        Tabela(Eliminada(new CausasDaEliminacaoNoCurso(["Primeira causa.", "Segunda causa."]))).Linhas[0][Motivo]
            .Should().Be("Primeira causa; Segunda causa.");

    [Theory(DisplayName = "Cada situação sai com o texto dela")]
    [InlineData(SituacaoNoDocumento.EmListaDeEspera)]
    [InlineData(SituacaoNoDocumento.ClassificadaEmOutroCurso)]
    [InlineData(SituacaoNoDocumento.NaoClassificada)]
    public void Da_SemVaga_MostraASituacao(SituacaoNoDocumento situacao)
    {
        IReadOnlyList<string> linha = Tabela(Classificada with { Vaga = null, Situacao = situacao }).Linhas[0];

        linha.Skip(4).Should().Equal("Não se aplica", "Não se aplica", TextosDaSituacaoNoDocumento.De(situacao), "Não se aplica");
    }

    [Theory(DisplayName = "A nota sai com vírgula, sem separador de milhar e com exatamente as casas da versão publicada")]
    [InlineData("700.0000", 2, "700,00")]
    [InlineData("612.3400", 2, "612,34")]
    [InlineData("612.3456", 4, "612,3456")]
    [InlineData("612.0000", 0, "612")]
    [InlineData("700", 1, "700,0")]
    [InlineData("1000.0000", 2, "1000,00")]
    public void Da_Nota_ComAsCasasPublicadas(string nota, int casas, string esperado)
    {
        decimal valor = decimal.Parse(nota, System.Globalization.CultureInfo.InvariantCulture);

        Tabela(Classificada with { NotaFinal = valor }, casas).Linhas[0][3].Should().Be(esperado);
    }

    [Fact(DisplayName = "A nota com casa significativa a mais é recusada, sem nota nem inscrição na mensagem")]
    public void Da_NotaComMaisCasas_Recusa() =>
        FluentActions.Invoking(static () => Tabela(Classificada with { NotaFinal = 612.3450m })).Should().Throw<ArgumentException>()
            .Which.Message.Should().Contain("as 2 da versão publicada").And.NotContainAny("612", "00000102", "Fernanda");

    [Fact(DisplayName = "Sem nome publicado, a coluna do nome não existe")]
    public void Da_SemNome_NaoTemAColuna()
    {
        TabelaDoDocumento tabela = Tabela(Classificada with { Pessoa = new("00000102", Nome: null) }, forma: new SemNome());

        tabela.Cabecalhos.Should().HaveCount(7).And.NotContain("Nome");
        tabela.Linhas[0].Take(3).Should().Equal("1", "00000102", "700,00");
    }

    [Fact(DisplayName = "Nome publicado que falta numa linha é recusado, sem o número de inscrição na mensagem")]
    public void Da_NomePublicadoAusente_Recusa() =>
        FluentActions.Invoking(static () => Tabela(Classificada with { Pessoa = new("00000102", Nome: null) })).Should().Throw<ArgumentException>()
            .Which.Message.Should().NotContain("00000102");

    [Fact(DisplayName = "No arquivo só com cursos vazios, a coluna do nome depende da forma pública, e não das linhas")]
    public void Da_SoCursosVazios_SegueAFormaDoNome()
    {
        ArquivoDoAnexo<LinhaDaClassificacao> vazio = Arquivo(Parte<LinhaDaClassificacao>("Física"), Parte<LinhaDaClassificacao>("Química"));

        DocumentoComTabelas comNome = TabelasDoResultado.Da(vazio, Preliminar, new NomeAbreviado("regra"), 2, Assinantes);
        DocumentoComTabelas semNome = TabelasDoResultado.Da(vazio, Preliminar, new SemNome(), 2, Assinantes);

        comNome.Secoes.Should().HaveCount(2).And.AllSatisfy(static s => s.Tabelas[0].Cabecalhos.Should().HaveCount(8).And.Contain("Nome"));
        semNome.Secoes.Should().HaveCount(2).And.AllSatisfy(static s => s.Tabelas[0].Cabecalhos.Should().HaveCount(7).And.NotContain("Nome"));
        comNome.Secoes[0].Tabelas[0].Linhas.Should().ContainSingle().Which.Should().Equal(Enumerable.Repeat("Não se aplica", 7).Prepend("Nenhuma inscrição"));
    }

    [Fact(DisplayName = "Cada curso é uma seção com o nome, o grau, o local e o turno, na ordem do arquivo, e a legenda diz o que a tabela traz")]
    public void Da_DoisCursos_UmaSecaoPorCurso()
    {
        DocumentoComTabelas documento = TabelasDoResultado.Da(Arquivo(Parte("Química", Classificada), Parte("Física", Classificada)), Preliminar, new NomeCompleto(), 2, Assinantes);

        documento.Titulo.Should().Be($"Anexo I – Classificação{FimDoTitulo}");
        documento.Orientacao.Should().Be(OrientacaoDaPagina.Deitada);
        documento.Assinantes.Should().BeSameAs(Assinantes);
        documento.Secoes.Select(static secao => secao.Titulo).Should().Equal(Quimica, Fisica);
        documento.Secoes.Select(static secao => secao.Tabelas.Should().ContainSingle().Which.Legenda)
            .Should().Equal($"Classificação do curso {Quimica}", $"Classificação do curso {Fisica}");
    }

    [Fact(DisplayName = "O curso dividido traz o número da parte no título da seção")]
    public void Da_CursoDividido_MostraAParte()
    {
        ArquivoDoAnexo<LinhaDaClassificacao> arquivo = new(2, 3, [Parte("Física", Classificada) with { Numero = 2, Total = 4 }]);

        DocumentoComTabelas documento = TabelasDoResultado.Da(arquivo, Preliminar, new NomeCompleto(), 2, Assinantes);

        documento.Titulo.Should().Be($"Anexo I – Classificação – parte 2 de 3{FimDoTitulo}");
        documento.Secoes.Should().ContainSingle().Which.Titulo.Should().Be($"{Fisica} – parte 2 de 4");
    }

    private static TabelaDoDocumento Tabela(LinhaDaClassificacao linha, int casas = 2, FormaDoNomePublico? forma = null) =>
        TabelasDoResultado.Da(Arquivo(Parte("Física", linha)), Preliminar, forma ?? new NomeCompleto(), casas, Assinantes).Secoes[0].Tabelas[0];
}

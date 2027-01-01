namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ArquivosDeAnexoDeTeste;

public sealed class ListaDaChamadaTests
{
    private static readonly Guid Inscricao = Guid.NewGuid();
    private static readonly Guid Oferta = Guid.NewGuid();
    private static readonly CopiaDaOfertaDeCurso Curso = CopiaDaOfertaDeCurso.Criar("CURSO", "Física", "Licenciatura", "Faculdade", "Marabá", "REGULAR", ["NOTURNO"]).Value!;
    private static readonly LinhaDaListaDaChamada Linha = new("123", Inscricao, Oferta, Curso,
        [new(TipoDeBanca.AnaliseDocumental, SituacaoDaAnaliseNaLista.Indeferida, [new("Documento ausente", ["2.1"])])]);

    [Fact]
    public void Montar_AnalisesIndeferidas_MostraColunasEDetalhes()
    {
        TabelaDoDocumento tabela = Tabela([Linha], new NomeCompleto());
        tabela.Cabecalhos.Should().Equal("Número de inscrição", "Nome", "Análise documental", "Motivo");
        tabela.Linhas.Single().Should().ContainInOrder("123", "Pessoa Exemplo", "Indeferida",
            "Análise documental: Documento ausente (itens do edital: 2.1)");
    }

    [Fact]
    public void Montar_DoisMotivosIndeferidos_LigaCadaUmAosItensDoEdital()
    {
        LinhaDaListaDaChamada linha = Linha with
        {
            Analises = [new(TipoDeBanca.AnaliseDocumental, SituacaoDaAnaliseNaLista.Indeferida,
                [new("Documento ausente", ["2.1"]), new("Renda acima do limite", ["3.2", "3.1"])])],
        };

        string motivo = Tabela([linha], new NomeCompleto()).Linhas.Single()[3];

        motivo.Should().Be("Análise documental: Documento ausente (itens do edital: 2.1); "
            + "Análise documental: Renda acima do limite (itens do edital: 3.1; 3.2)");
    }

    [Fact]
    public void Montar_MotivosDeDuasBancas_SegueAsColunasEDeduplicaPorBanca()
    {
        TabelaDoDocumento tabela = Tabela([LinhaComDuasBancasIndeferidas()], new NomeCompleto());

        tabela.Cabecalhos.Should().Equal("Número de inscrição", "Nome", "Entrevista", "Correção de redações", "Motivo");
        tabela.Linhas.Single()[4].Should().Be("Entrevista: Documento ausente (itens do edital: 2.1); "
            + "Entrevista: Renda acima do limite (itens do edital: 3.2); Correção de redações: Falta página (itens do edital: 4.1)");
    }

    [Theory]
    [InlineData(0, "Deferida")]
    [InlineData(2, "Sem avaliação")]
    [InlineData(-1, "Sem avaliação")]
    public void Montar_Situacao_MostraTexto(int codigo, string esperado)
    {
        AnaliseNaLista[] analises = codigo < 0 ? [] : [new(TipoDeBanca.AnaliseDocumental, (SituacaoDaAnaliseNaLista)codigo, [])];
        Tabela([Linha with { Analises = analises }], new SemNome(), [TipoDeBanca.AnaliseDocumental]).Linhas.Single().Should().Contain(esperado);
    }

    [Fact]
    public void Cabecalhos_IndicaQuemIdentificaPessoa()
    {
        ColunaDoArquivoDoResultado[] pdf = [.. TabelaDaListaDaChamada.Cabecalhos(
            FormatoDeDocumento.Pdf, new NomeCompleto(), [TipoDeBanca.AnaliseDocumental])];

        pdf.Select(static coluna => (coluna.Cabecalho, coluna.IdentificaPessoa)).Should().Equal(
            ("Número de inscrição", true), ("Nome", true), ("Análise documental", false), ("Motivo", false));
        TabelaDaListaDaChamada.Cabecalhos(FormatoDeDocumento.Ods, new NomeCompleto(), [TipoDeBanca.AnaliseDocumental])[0]
            .Should().Be(new ColunaDoArquivoDoResultado("Curso", false));
    }

    [Fact]
    public void Montar_DadosDaLista_NaoExibeDadosExcluidos()
    {
        LinhaDaListaDaChamada linha = Linha;
        TabelaDoDocumento tabela = Tabela([linha], new NomeCompleto());
        var cursos = new CursoNoAnexo<LinhaDaListaDaChamada>[] { new(Oferta, Curso, [linha]) };
        PlanilhaDoResultado planilha = TabelaDaListaDaChamada.Planilha(cursos, Preliminar, new NomeCompleto(),
            new Dictionary<Guid, string> { [Inscricao] = "Pessoa Exemplo" }, TabelaDaListaDaChamada.Tipos([linha]));
        string[] proibidos = ["JUSTIFICATIVA-FICTICIA-RESERVADA", "EXPLICACAO-FICTICIA-RESERVADA", "cor ou raça", "aspecto fenotípico",
            "marcação", "voto", "autoria", "CPF", "renda", "laudo", "modalidade", "opção de curso"];
        string[] textos = [JsonSerializer.Serialize(linha), .. tabela.Cabecalhos, .. tabela.Linhas.SelectMany(static item => item),
            .. planilha.Colunas.Select(static coluna => coluna.Cabecalho), .. planilha.Linhas.SelectMany(static item => item)];
        foreach (string texto in textos)
            foreach (string proibido in proibidos)
                texto.Should().NotContainEquivalentOf(proibido);
    }

    [Fact]
    public void Calcular_DadosAlterados_AlteraResumo()
    {
        string original = Resumo([Linha]);
        foreach (LinhaDaListaDaChamada diferente in LinhasAlteradas())
            Resumo([diferente]).Should().NotBe(original);
        Resumo([Linha], new NomeCompleto()).Should().NotBe(original);
    }

    [Fact]
    public void Calcular_ResultadoAlterado_AlteraResumo()
    {
        string original = Resumo([Linha]);
        ResumoDaListaDaChamada.Calcular([Linha], new SemNome(), [], Preliminar with { NomeDoProcesso = "Outro processo" }).Should().NotBe(original);
        ResumoDaListaDaChamada.Calcular([Linha], new SemNome(), [], Preliminar with { NomeDoItem = "Outra fase e chamada" }).Should().NotBe(original);
        ResumoDaListaDaChamada.Calcular([Linha], new SemNome(), [], Preliminar with { Papel = PapelDaPublicacaoPrevista.Definitivo }).Should().NotBe(original);
    }

    private static LinhaDaListaDaChamada[] LinhasAlteradas() =>
        [
            Linha with { NumeroDaInscricao = "456" }, Linha with { InscricaoId = Guid.NewGuid() },
            Linha with { OfertaCursoOrigemId = Guid.NewGuid() }, Linha with { Curso = OutroCurso() },
            Linha with { Analises = [new(TipoDeBanca.AnaliseDocumental, SituacaoDaAnaliseNaLista.Deferida, [])] },
            Linha with { Analises = [new(TipoDeBanca.AnaliseDocumental, SituacaoDaAnaliseNaLista.Indeferida, [new("Outro motivo", ["2.1"])])] },
            Linha with { Analises = [new(TipoDeBanca.AnaliseDocumental, SituacaoDaAnaliseNaLista.Indeferida, [new("Documento ausente", ["2.2"])])] },
        ];

    [Fact]
    public void Calcular_OrdemDeLeitura_MantemResumo()
    {
        LinhaDaListaDaChamada outra = Linha with { InscricaoId = Guid.NewGuid(), NumeroDaInscricao = "456" };
        Resumo([Linha, outra]).Should().Be(Resumo([outra, Linha]));
    }

    private static string Resumo(LinhaDaListaDaChamada[] linhas, FormaDoNomePublico? forma = null) =>
        ResumoDaListaDaChamada.Calcular(linhas, forma ?? new SemNome(), [], Preliminar);

    private static LinhaDaListaDaChamada LinhaComDuasBancasIndeferidas() => Linha with
    {
        Analises =
        [
            new(TipoDeBanca.CorrecaoDeRedacoes, SituacaoDaAnaliseNaLista.Indeferida, [new("Falta página", ["4.1"])]),
            new(TipoDeBanca.Entrevista, SituacaoDaAnaliseNaLista.Indeferida,
                [new("Renda acima do limite", ["3.2"]), new("Documento ausente", ["2.1"]), new("Documento ausente", ["2.1"])]),
        ],
    };

    private static CopiaDaOfertaDeCurso OutroCurso() =>
        CopiaDaOfertaDeCurso.Criar("OUTRO", "Química", "Licenciatura", "Faculdade", "Marabá", "REGULAR", ["NOTURNO"]).Value!;

    private static TabelaDoDocumento Tabela(LinhaDaListaDaChamada[] linhas, FormaDoNomePublico forma, TipoDeBanca[]? tipos = null)
    {
        var parte = new ParteDoCurso<LinhaDaListaDaChamada>(new(Oferta, Curso, linhas), 1, 1);
        var arquivo = new ArquivoDoAnexo<LinhaDaListaDaChamada>(1, 1, [parte]);
        return TabelaDaListaDaChamada.Montar(arquivo, Preliminar, forma, new Dictionary<Guid, string> { [Inscricao] = "Pessoa Exemplo" }, Assinantes, tipos ?? TabelaDaListaDaChamada.Tipos(linhas))
            .Secoes.Single().Tabelas.Single();
    }
}

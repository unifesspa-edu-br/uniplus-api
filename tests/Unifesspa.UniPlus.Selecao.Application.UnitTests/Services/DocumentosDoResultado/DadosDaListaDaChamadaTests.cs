namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using System.Globalization;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using static ArquivosDeAnexoDeTeste;

public sealed class DadosDaListaDaChamadaTests
{
    private readonly Guid _inscricao = Guid.NewGuid();
    private readonly Guid _oferta = Guid.NewGuid();
    private static readonly CopiaDaOfertaDeCurso Curso = CopiaDaOfertaDeCurso.Criar("CURSO", "Física", "Licenciatura", "Faculdade", "Marabá", "REGULAR", ["NOTURNO"]).Value!;
    private static readonly AssinantesDaEmissao AssinantesDaEmissao = AssinantesDaEmissao.Criar([new AssinanteApto(1, "conta", "Pessoa Exemplo")]);

    [Fact]
    public void Montar_NomeAusente_Recusa()
    {
        DadosDaListaDaChamada dados = Dados(new NomeCompleto());
        Action montar = () => dados.Montar(new Dictionary<Guid, string>(), AssinantesDaEmissao);
        montar.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Montar_SemNome_ProduzArquivoDaHabilitacao()
    {
        ArquivoPdfAConverter arquivo = Dados(new SemNome()).Montar(new Dictionary<Guid, string>(), AssinantesDaEmissao).OfType<ArquivoPdfAConverter>().Single();
        arquivo.Anexo.Should().Be(AnexoDoResultado.ResultadoDaHabilitacao);
        arquivo.Inscricoes.Should().Equal(_inscricao);
        arquivo.MontarTabelas().Secoes.Single().Tabelas.Single().Cabecalhos.Should().NotContain("Nome");
    }

    [Fact]
    public void Montar_CursosNaOrdemDaConfiguracao_PreservaOrdemNaPlanilha()
    {
        Guid primeiroCurso = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
        Guid segundoCurso = Guid.Empty;
        LinhaDaListaDaChamada[] linhas = [Linha() with { OfertaCursoOrigemId = primeiroCurso, NumeroDaInscricao = "002" },
            Linha() with { OfertaCursoOrigemId = primeiroCurso, NumeroDaInscricao = "001" },
            Linha() with { OfertaCursoOrigemId = segundoCurso, NumeroDaInscricao = "003" }];
        DadosDaListaDaChamada dados = new(linhas, new SemNome(), [], Preliminar, "Local", Guid.NewGuid(), NullLogger.Instance);
        PlanilhaDoResultado planilha = dados.Montar(new Dictionary<Guid, string>(), AssinantesDaEmissao)
            .OfType<ArquivoDePlanilhaAConverter>().Single().Planilha;
        planilha.Linhas.Select(static linha => linha[1]).Should().Equal("001", "002", "003");
    }

    [Fact]
    public void Montar_AnexoDividido_PlanilhaReuneLinhasEColunasDosPdfs()
    {
        LinhaDaListaDaChamada[] linhas = [.. Enumerable.Range(0, 2000).Select(i => Linha() with { OfertaCursoOrigemId = Guid.Empty, NumeroDaInscricao = i.ToString("D4", CultureInfo.InvariantCulture) }),
            Linha() with { NumeroDaInscricao = "2000", Analises = [new(TipoDeBanca.Entrevista, SituacaoDaAnaliseNaLista.Deferida, [])] }];
        DadosDaListaDaChamada dados = new(linhas, new SemNome(), [], Preliminar, "Local", Guid.NewGuid(), NullLogger.Instance);
        IReadOnlyList<ArquivoAConverter> arquivos = dados.Montar(new Dictionary<Guid, string>(), AssinantesDaEmissao);
        TabelaDoDocumento[] pdfs = arquivos.OfType<ArquivoPdfAConverter>().Select(static arquivo => arquivo.MontarTabelas().Secoes.Single().Tabelas.Single()).ToArray();
        PlanilhaDoResultado planilha = arquivos.OfType<ArquivoDePlanilhaAConverter>().Single().Planilha;
        pdfs.Should().HaveCount(2);
        foreach (TabelaDoDocumento pdf in pdfs) pdf.Cabecalhos.Should().Equal(planilha.Colunas.Skip(1).Select(static coluna => coluna.Cabecalho));
        planilha.Linhas.Select(static linha => linha.Skip(1)).Should().Equal(pdfs.SelectMany(static pdf => pdf.Linhas), (a, b) => a.SequenceEqual(b));
        planilha.Colunas[0].Cabecalho.Should().Be("Curso");
        planilha.Linhas.Should().HaveCount(2001);
        pdfs[0].Linhas[0].Should().Contain("Sem avaliação");
    }

    [Fact]
    public void Resumo_NomeGravadoAlterado_Muda()
    {
        NomeGravado nome = new(_inscricao, "nome", "valor", false);
        string primeiro = ResumoDaListaDaChamada.Calcular([Linha()], new NomeCompleto(), [nome], Preliminar);
        string outro = ResumoDaListaDaChamada.Calcular([Linha()], new NomeCompleto(), [nome with { Valor = "outro" }], Preliminar);
        outro.Should().NotBe(primeiro);
    }

    [Fact]
    public void Resumo_ViradaDoDia_NaoDesatualizaALista()
    {
        DadosDaListaDaChamada primeiro = new([Linha()], new SemNome(), [], Preliminar, "Marabá, 1 de janeiro", Guid.NewGuid(), NullLogger.Instance);
        DadosDaListaDaChamada seguinte = new([Linha()], new SemNome(), [], Preliminar, "Marabá, 2 de janeiro", Guid.NewGuid(), NullLogger.Instance);

        seguinte.ResumoSemAssinantes.Should().Be(primeiro.ResumoSemAssinantes);
    }

    private DadosDaListaDaChamada Dados(FormaDoNomePublico forma) => new(
        [Linha()], forma, [], Preliminar, "Local", Guid.NewGuid(), NullLogger.Instance);

    private LinhaDaListaDaChamada Linha() => new("123", _inscricao, _oferta, Curso,
        [new(TipoDeBanca.AnaliseDocumental, SituacaoDaAnaliseNaLista.Deferida, [])]);
}

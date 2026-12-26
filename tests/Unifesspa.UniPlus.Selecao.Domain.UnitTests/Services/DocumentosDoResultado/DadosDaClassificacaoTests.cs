namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class DadosDaClassificacaoTests
{
    private static readonly Guid Documento = Guid.CreateVersion7();

    private readonly RegistroEmMemoria _registro = new();

    [Fact(DisplayName = "Os dois anexos saem em ordem, cada um em PDF e em planilha, com as inscrições de cada arquivo e quem assina")]
    public void Montar_DoisAnexos_DivideEmArquivos()
    {
        DadosDoDocumentoDoResultado dados = Dados(new NomeCompleto());

        IReadOnlyList<ArquivoAConverter> arquivos = Montar(dados, Nomes(dados));

        arquivos.Select(static arquivo => (arquivo.Anexo, arquivo.Formato, arquivo.Parte, arquivo.Total)).Should().Equal(
            (AnexoDoResultado.Classificacao, FormatoDeDocumento.Pdf, 1, 1), (AnexoDoResultado.Classificacao, FormatoDeDocumento.Ods, 1, 1),
            (AnexoDoResultado.ListaDeEspera, FormatoDeDocumento.Pdf, 1, 1), (AnexoDoResultado.ListaDeEspera, FormatoDeDocumento.Ods, 1, 1));
        arquivos[0].Inscricoes.Should().BeEquivalentTo(dados.Inscricoes.Select(static inscricao => inscricao.InscricaoId));
        arquivos[1].Inscricoes.Should().Equal(arquivos[0].Inscricoes);
        arquivos.Select(static arquivo => Path.GetExtension(arquivo.NomeDoArquivo)).Should().Equal(".pdf", ".ods", ".pdf", ".ods");
        DocumentoComTabelas primeiro = arquivos.Cast<ArquivoPdfAConverter>().First().MontarTabelas();
        primeiro.Assinantes.Nomes.Should().Equal(CadastroDeAssinantesDeTeste.NomeDeBreno);
        primeiro.Assinantes.LocalEData.Should().Be("Marabá/PA, 22 de janeiro de 2027");
    }

    [Fact(DisplayName = "Com o nome abreviado, nenhum arquivo traz o nome completo")]
    public void Montar_NomeAbreviado_NuncaTrazONomeCompleto()
    {
        DadosDoDocumentoDoResultado dados = Dados(new NomeAbreviado(RegrasDeNomeAbreviado.Vigente));
        Dictionary<Guid, string> nomes = dados.Inscricoes.ToDictionary(
            static inscricao => inscricao.InscricaoId, static _ => "Fernanda Lima Nogueira Drumond");

        string[] textos = Textos(Montar(dados, nomes));

        textos.Should().Contain("F. L. N. Drumond");
        Planilhas(Montar(dados, nomes)).SelectMany(static planilha => planilha.Linhas).Should()
            .Contain(static linha => linha.Contains("F. L. N. Drumond"));
        textos.Should().NotContain(static texto => texto.Contains("Fernanda", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Quando a versão não divulga o nome, os arquivos saem sem nenhum nome decifrado")]
    public void Montar_SemNome_NaoExigeNome()
    {
        IReadOnlyList<ArquivoAConverter> arquivos = Montar(Dados(new SemNome()), new Dictionary<Guid, string>());

        Planilhas(arquivos).Should().HaveCount(2).And.OnlyContain(static planilha => planilha.Colunas.All(static coluna => coluna.Cabecalho != "Nome"));
        _registro.Linhas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Faltando nome, nada é montado, e o registro diz só o documento e quantas inscrições")]
    public void Montar_FaltaNome_RegistraSoAQuantidade()
    {
        DadosDoDocumentoDoResultado dados = Dados(new NomeCompleto());
        Dictionary<Guid, string> nomes = Nomes(dados);
        InscricaoNoDocumento semNome = dados.Inscricoes.First();
        nomes.Remove(semNome.InscricaoId);

        FluentActions.Invoking(() => Montar(dados, nomes)).Should().Throw<InvalidOperationException>()
            .Which.Message.Should().NotContain(semNome.NumeroInscricao);
        _registro.Linhas.Should().Equal((LogLevel.Error,
            $"O documento do resultado {Documento} não foi montado: o nome é publicado e 1 inscrição(ões) do cálculo não o têm."));
    }

    [Fact(DisplayName = "A planilha de cada anexo traz o curso e as mesmas colunas, linhas, ordem e inscrições de todas as partes em PDF")]
    public void Montar_CursoDivididoEntrePdfs_PlanilhaComAsMesmasLinhas()
    {
        DadosDoDocumentoDoResultado dados = DadosDeUmCursoCom(2600);

        IReadOnlyList<ArquivoAConverter> arquivos = Montar(dados, Nomes(dados));

        arquivos.GroupBy(static arquivo => arquivo.Anexo).Should().HaveCount(2).And.AllSatisfy(ConferirPlanilhaIgualAosPdfs);
    }

    private static DadosDoDocumentoDoResultado DadosDeUmCursoCom(int quantidade)
    {
        VagasDeclaradas vagas = DocumentoDeTeste.Vagas(1, new("AC", 2), new("LI_EP", 1));
        CalculoDaClassificacao calculo = ApoioDoCalculoDaClassificacao.Registrar(DocumentoDeTeste.Calcular(vagas,
            [.. Enumerable.Range(1000, quantidade).Select(static numero =>
                Pessoa(numero, ComNota(700m)).Concorrendo("AC LI_EP").Escolhendo(DocumentoDeTeste.CursoA))]));
        return new(calculo, vagas, DocumentoDeTeste.CorteEFalta, new NomeCompleto(), [.. Enumerable.Range(1000, quantidade)
            .Select(static numero => new InscricaoNoDocumento(Identidade(numero), $"{numero:D8}", "Pessoa Fictícia", null))]);
    }

    private static void ConferirPlanilhaIgualAosPdfs(IGrouping<AnexoDoResultado, ArquivoAConverter> anexo)
    {
        ArquivoPdfAConverter[] pdfs = [.. anexo.OfType<ArquivoPdfAConverter>()];
        ArquivoDePlanilhaAConverter planilha = anexo.OfType<ArquivoDePlanilhaAConverter>().Should().ContainSingle().Subject;
        TabelaDoDocumento[] tabelas = [.. pdfs.SelectMany(static pdf => pdf.MontarTabelas().Secoes).SelectMany(static secao => secao.Tabelas)];

        pdfs.Should().HaveCount(2, $"o curso tem de sair dividido no anexo {anexo.Key}");
        planilha.Planilha.Colunas.Select(static coluna => coluna.Cabecalho).Should().Equal(["Curso", .. tabelas[0].Cabecalhos]);
        planilha.Planilha.Colunas.Sum(static coluna => coluna.LarguraEmMilimetros).Should().BeLessThanOrEqualTo(277, "a página deitada tem essa largura");
        planilha.Planilha.Linhas.Select(static linha => string.Join('|', linha)).Should().Equal(tabelas.SelectMany(static tabela =>
            tabela.Linhas.Select(linha => string.Join('|', [CursoDaLegenda(tabela), .. linha]))));
        planilha.Inscricoes.Should().BeEquivalentTo(pdfs.SelectMany(static pdf => pdf.Inscricoes).Distinct());
    }

    private static string CursoDaLegenda(TabelaDoDocumento tabela) =>
        tabela.Legenda[(tabela.Legenda.IndexOf("do curso ", StringComparison.Ordinal) + "do curso ".Length)..];

    private static PlanilhaDoResultado[] Planilhas(IReadOnlyList<ArquivoAConverter> arquivos) =>
        [.. arquivos.OfType<ArquivoDePlanilhaAConverter>().Select(static arquivo => arquivo.Planilha)];

    private static string[] Textos(IReadOnlyList<ArquivoAConverter> arquivos) => [.. arquivos.OfType<ArquivoPdfAConverter>()
        .SelectMany(static arquivo => arquivo.MontarTabelas().Secoes).SelectMany(static secao => secao.Tabelas)
        .SelectMany(static tabela => tabela.Linhas).SelectMany(static linha => linha),
        .. Planilhas(arquivos).SelectMany(static planilha => planilha.Linhas).SelectMany(static linha => linha)];

    private static DadosDoDocumentoDoResultado Dados(FormaDoNomePublico forma)
    {
        VagasDeclaradas vagas = DocumentoDeTeste.Vagas(1, new("AC", 2), new("LI_EP", 1));
        return DocumentoDeTeste.Dados(DocumentoDeTeste.EliminadaSoNoCursoB(DocumentoDeTeste.Vagas(2, new("AC", 2), new("LI_EP", 1))), vagas, forma);
    }

    private static Dictionary<Guid, string> Nomes(DadosDoDocumentoDoResultado dados) =>
        dados.Inscricoes.ToDictionary(static inscricao => inscricao.InscricaoId, static _ => "Pessoa Fictícia");

    private IReadOnlyList<ArquivoAConverter> Montar(DadosDoDocumentoDoResultado dados, IReadOnlyDictionary<Guid, string> nomes)
    {
        ResultadoNoDocumento resultado = new("Processo Seletivo Fictício 2027", IdentificadorLegivel.Criar("ps-ficticio-2027").Value!,
            "Resultado da classificação", PapelDaPublicacaoPrevista.Preliminar, ConfiguracaoPublicadaDeTeste.Localidade);
        DadosDaClassificacao daClassificacao = new(
            new(dados, new string('a', 64), [], resultado, 2), "Marabá/PA, 22 de janeiro de 2027", Documento, _registro);
        return daClassificacao.Montar(nomes, CadastroDeAssinantesDeTeste.SoBrenoApto());
    }

    private sealed class RegistroEmMemoria : ILogger
    {
        internal List<(LogLevel Nivel, string Mensagem)> Linhas { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Linhas.Add((logLevel, formatter(state, exception)));
    }
}

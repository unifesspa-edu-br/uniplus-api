namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DadosDaClassificacaoTests
{
    private static readonly Guid Documento = Guid.CreateVersion7();

    private readonly RegistroEmMemoria _registro = new();

    [Fact(DisplayName = "Os dois anexos saem em ordem, cada arquivo com as inscrições dele e quem assina")]
    public void Montar_DoisAnexos_DivideEmArquivos()
    {
        DadosDoDocumentoDoResultado dados = Dados(new NomeCompleto());

        IReadOnlyList<ArquivoAConverter> arquivos = Montar(dados, Nomes(dados));

        arquivos.Select(static arquivo => (arquivo.Anexo, arquivo.Parte, arquivo.Total)).Should().Equal(
            (AnexoDoResultado.Classificacao, 1, 1), (AnexoDoResultado.ListaDeEspera, 1, 1));
        arquivos[0].Inscricoes.Should().BeEquivalentTo(dados.Inscricoes.Select(static inscricao => inscricao.InscricaoId));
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
        textos.Should().NotContain(static texto => texto.Contains("Fernanda", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Quando a versão não divulga o nome, os arquivos saem sem nenhum nome decifrado")]
    public void Montar_SemNome_NaoExigeNome()
    {
        Montar(Dados(new SemNome()), new Dictionary<Guid, string>()).Should().NotBeEmpty();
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

    private static string[] Textos(IReadOnlyList<ArquivoAConverter> arquivos) => [.. arquivos.Cast<ArquivoPdfAConverter>()
        .SelectMany(static arquivo => arquivo.MontarTabelas().Secoes).SelectMany(static secao => secao.Tabelas)
        .SelectMany(static tabela => tabela.Linhas).SelectMany(static linha => linha)];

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

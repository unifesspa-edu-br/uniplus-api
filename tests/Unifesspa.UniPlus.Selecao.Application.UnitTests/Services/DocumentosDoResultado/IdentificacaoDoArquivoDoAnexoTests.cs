namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ArquivosDeAnexoDeTeste;

public sealed class IdentificacaoDoArquivoDoAnexoTests
{
    [Theory(DisplayName = "O título traz a parte só quando o anexo sai em mais de um arquivo, e termina com o resultado e o processo")]
    [InlineData(1, 1, "Anexo I – Classificação", "Anexo II – Lista de espera")]
    [InlineData(1, 2, "Anexo I – Classificação – parte 1 de 2", "Anexo II – Lista de espera – parte 1 de 2")]
    [InlineData(12, 12, "Anexo I – Classificação – parte 12 de 12", "Anexo II – Lista de espera – parte 12 de 12")]
    public void Da_Titulo_ComAParteSeHouverMaisDeUma(int numero, int total, string classificacao, string listaDeEspera)
    {
        DaClassificacao(numero, total).Titulo.Should().Be(classificacao + FimDoTitulo);
        DaListaDeEspera(numero, total).Titulo.Should().Be(listaDeEspera + FimDoTitulo);
    }

    [Theory(DisplayName = "O nome do arquivo traz o identificador do processo, o papel do resultado, o anexo e a parte")]
    [InlineData(1, 1, "psr-2027-edital-50 – Resultado preliminar – Anexo I.pdf", "psr-2027-edital-50 – Resultado preliminar – Anexo II.pdf")]
    [InlineData(1, 2, "psr-2027-edital-50 – Resultado preliminar – Anexo I – parte 1 de 2.pdf", "psr-2027-edital-50 – Resultado preliminar – Anexo II – parte 1 de 2.pdf")]
    public void Da_NomeDoArquivo_ComOIdentificador(int numero, int total, string classificacao, string listaDeEspera)
    {
        DaClassificacao(numero, total).NomeDoArquivo.Should().Be(classificacao);
        DaListaDeEspera(numero, total).NomeDoArquivo.Should().Be(listaDeEspera);
    }

    [Fact(DisplayName = "A planilha traz o anexo inteiro: o título e o nome do arquivo não têm número de parte, e a extensão é ods")]
    public void DaPlanilha_SemNumeroDeParte_ComExtensaoOds()
    {
        IdentificacaoDoArquivoDoAnexo classificacao = IdentificacaoDoArquivoDoAnexo.DaPlanilhaDaClassificacao(Preliminar);
        IdentificacaoDoArquivoDoAnexo listaDeEspera = IdentificacaoDoArquivoDoAnexo.DaPlanilhaDaListaDeEspera(Preliminar);

        (classificacao.Titulo, classificacao.NomeDoArquivo).Should()
            .Be(("Anexo I – Classificação" + FimDoTitulo, "psr-2027-edital-50 – Resultado preliminar – Anexo I.ods"));
        (listaDeEspera.Titulo, listaDeEspera.NomeDoArquivo).Should()
            .Be(("Anexo II – Lista de espera" + FimDoTitulo, "psr-2027-edital-50 – Resultado preliminar – Anexo II.ods"));
    }

    [Fact(DisplayName = "O resultado preliminar e o definitivo do mesmo item têm título e nome de arquivo diferentes")]
    public void Da_PreliminarEDefinitivo_Diferem()
    {
        IdentificacaoDoArquivoDoAnexo definitivo = DaClassificacao(1, 1, Preliminar with { Papel = PapelDaPublicacaoPrevista.Definitivo });

        definitivo.Titulo.Should().Be("Anexo I – Classificação – Resultado da classificação (definitivo) – Processo Seletivo Regular - PSR/2027");
        definitivo.NomeDoArquivo.Should().Be("psr-2027-edital-50 – Resultado definitivo – Anexo I.pdf");
    }

    [Theory(DisplayName = "O nome mais longo possível, com o identificador de 64 caracteres e a parte 10 de 20, cabe na regra dos nomes de arquivo")]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo)]
    public void Da_NomeMaisLongo_AceitoPelaRegraDosNomes(PapelDaPublicacaoPrevista papel)
    {
        IdentificadorLegivel identificador = IdentificadorLegivel.Criar(new string('a', 64)).Value!;

        string nome = DaListaDeEspera(10, 20, Preliminar with { IdentificadorDoProcesso = identificador, Papel = papel }).NomeDoArquivo;

        nome.Length.Should().BeLessThanOrEqualTo(NomeDeArquivoEnviado.TamanhoMaximo);
        NomeDeArquivoEnviado.Normalizar(nome, "pdf").Should().Be(nome);
    }

    private static IdentificacaoDoArquivoDoAnexo DaClassificacao(int numero, int total, ResultadoNoDocumento? resultado = null) =>
        IdentificacaoDoArquivoDoAnexo.Da(new ArquivoDoAnexo<LinhaDaClassificacao>(numero, total, []), resultado ?? Preliminar);

    private static IdentificacaoDoArquivoDoAnexo DaListaDeEspera(int numero, int total, ResultadoNoDocumento? resultado = null) =>
        IdentificacaoDoArquivoDoAnexo.Da(new ArquivoDoAnexo<LinhaDaListaDeEspera>(numero, total, []), resultado ?? Preliminar);
}

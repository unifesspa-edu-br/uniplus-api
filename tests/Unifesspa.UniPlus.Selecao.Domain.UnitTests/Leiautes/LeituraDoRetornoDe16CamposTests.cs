namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Leiautes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

/// <summary>A leitura do retorno do INEP com 16 campos, que não traz os dados cadastrais.</summary>
public sealed class LeituraDoRetornoDe16CamposTests
{
    private static readonly PersonasDeTeste.PessoaFicticia Fernanda = PersonasDeTeste.Candidatas[0];
    private static readonly LeiauteDeRetornoDoInep De16Campos = CatalogoDeLeiautesDoInep.EnemRetornoV2;
    private static readonly LeiauteDeRetornoDoInep De20Campos = CatalogoDeLeiautesDoInep.EnemRetornoV1;

    private static readonly string[] AreasNaOrdemDoArquivo =
    [
        AreaDoEnem.CienciasDaNatureza, AreaDoEnem.CienciasHumanas, AreaDoEnem.Linguagens,
        AreaDoEnem.Matematica, AreaDoEnem.Redacao,
    ];

    private static LinhaDeRetorno Ler(string linha, LeiauteDeRetornoDoInep leiaute) =>
        LeitorDeArquivoDoInep.Ler(Bytes([linha]), leiaute).Value!.Linhas.Single();

    private static string[] NotasComAusencia(int[] ausentes) =>
        [.. NotasPadrao.Select((nota, posicao) => ausentes.Contains(posicao) ? "0" : nota)];

    private static string[] SituacoesComAusencia(int[] ausentes) =>
        [.. SituacoesPadrao.Select((situacao, posicao) => ausentes.Contains(posicao) ? "6" : situacao)];

    [Theory(DisplayName = "cada nota e cada situação vão para a sua área, também quando há falta a parte das provas")]
    [InlineData(new int[0])]
    [InlineData(new[] { 0 })]
    [InlineData(new[] { 1 })]
    [InlineData(new[] { 2 })]
    [InlineData(new[] { 3 })]
    [InlineData(new[] { 4 })]
    [InlineData(new[] { 1, 2, 4 })]
    [InlineData(new[] { 0, 3 })]
    [InlineData(new[] { 0, 1, 2, 3, 4 })]
    public void Ler_CadaNotaESituacaoVaoParaASuaArea(int[] ausentes)
    {
        string[] notas = NotasComAusencia(ausentes);

        LinhaDeRetorno linha = Ler(LinhaDe16Campos(Fernanda, 1, notas, SituacoesComAusencia(ausentes)), De16Campos);

        linha.Areas.Select(a => (a.Area, a.Nota, a.Situacao)).Should().BeEquivalentTo(AreasNaOrdemDoArquivo.Select((area, posicao) => (
            area,
            decimal.Parse(notas[posicao], System.Globalization.CultureInfo.InvariantCulture),
            ausentes.Contains(posicao) ? SituacaoDaProvaNoEnem.Ausente : SituacaoDaProvaNoEnem.Presente)));
    }

    [Fact(DisplayName = "com os mesmos dados, o de 16 campos diz o mesmo que o de 20, sem o sexo")]
    public void Ler_MesmosDados_MesmoResultadoQueODe20Campos()
    {
        int[] faltaNoSegundoDia = [0, 3];
        string[] notas = NotasComAusencia(faltaNoSegundoDia);
        string[] situacoes = SituacoesComAusencia(faltaNoSegundoDia);

        LinhaDeRetorno de16 = Ler(LinhaDe16Campos(Fernanda, 1, notas, situacoes), De16Campos);
        LinhaDeRetorno de20 = Ler(Linha(Fernanda, 1, notas, situacoes), De20Campos);

        de16.Should().BeEquivalentTo(de20 with { Sexo = null });
        de16.ChaveDeIgualdade.Should().Be(de20.ChaveDeIgualdade);
    }

    [Fact(DisplayName = "sem a coluna de sexo, a linha é lida com o sexo não informado")]
    public void Ler_SemColunaDeSexo_SexoNulo()
    {
        LinhaDeRetorno linha = Ler(LinhaDe16Campos(Fernanda, 1), De16Campos);

        linha.Sexo.Should().BeNull();
        linha.Nome.Should().Be(Fernanda.Nome);
    }

    [Theory(DisplayName = "o indicador e a língua estrangeira não alteram o que é lido")]
    [InlineData("S", "Espanhol")]
    [InlineData("", "")]
    public void Ler_IndicadorELingua_NaoAlteram(string indicador, string linguaEstrangeira)
    {
        LinhaDeRetorno alterada = Ler(
            LinhaDe16Campos(Fernanda, 1, indicador: indicador, linguaEstrangeira: linguaEstrangeira), De16Campos);

        alterada.Should().BeEquivalentTo(Ler(LinhaDe16Campos(Fernanda, 1), De16Campos));
    }

    [Fact(DisplayName = "o 16º campo preenchido recusa o arquivo")]
    public void Ler_UltimoCampoPreenchido_Recusa()
    {
        Result<ArquivoDeRetornoLido> resultado = LeitorDeArquivoDoInep.Ler(
            Bytes([LinhaDe16Campos(Fernanda, 1, ultimoCampo: "x")]), De16Campos);

        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.ArquivoForaDoLeiaute);
        resultado.Error.Message.Should().Be("Linha 1, coluna 16 (campo sem uso): valor fora do formato do leiaute.");
    }

    [Fact(DisplayName = "uma linha de 20 campos depois de uma válida recusa o arquivo inteiro")]
    public void Ler_LinhaDoOutroFormatoDepoisDeUmaValida_RecusaOArquivo()
    {
        Result<ArquivoDeRetornoLido> resultado = LeitorDeArquivoDoInep.Ler(
            Bytes([LinhaDe16Campos(Fernanda, 1), Linha(Fernanda, 2)]), De16Campos);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Message.Should().Be("Linha 2: o arquivo tem 20 campos e o leiaute escolhido espera 16.");
    }

    [Theory(DisplayName = "o arquivo com a quantidade de campos do outro formato é recusado, e a mensagem só diz as quantidades")]
    [InlineData(16, 20)]
    [InlineData(20, 16)]
    public void Ler_QuantidadeDeCamposDoOutroFormato_Recusa(int camposDoArquivo, int camposEsperados)
    {
        string linha = camposDoArquivo == 16 ? LinhaDe16Campos(Fernanda, 1) : Linha(Fernanda, 1);

        Result<ArquivoDeRetornoLido> resultado = LeitorDeArquivoDoInep.Ler(
            Bytes([linha]), camposEsperados == 16 ? De16Campos : De20Campos);

        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.ArquivoForaDoLeiaute);
        resultado.Error.Message.Should().Be(
            $"Linha 1: o arquivo tem {camposDoArquivo} campos e o leiaute escolhido espera {camposEsperados}.");
    }
}

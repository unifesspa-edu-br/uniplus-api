namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DefinicaoDaRespostaTests
{
    [Theory(DisplayName = "A definição da resposta aceita só o valor que cabe na coluna do tipo")]
    [InlineData(TipoDoValorDeResposta.Data, false, "\"2001-03-09\"", true)]
    [InlineData(TipoDoValorDeResposta.Data, false, "\"09/03/2001\"", false)]
    [InlineData(TipoDoValorDeResposta.Numero, false, "18", true)]
    [InlineData(TipoDoValorDeResposta.Numero, false, "\"18\"", false)]
    [InlineData(TipoDoValorDeResposta.Opcao, true, "[\"LB_PPI\",\"AC\"]", true)]
    [InlineData(TipoDoValorDeResposta.Opcao, true, "\"LB_PPI\"", false)]
    [InlineData(TipoDoValorDeResposta.Opcao, false, "[\"LB_PPI\"]", false)]
    [InlineData(TipoDoValorDeResposta.Opcao, false, "\"\"", false)]
    [InlineData(TipoDoValorDeResposta.Municipio, false, "\"2927408\"", true)]
    [InlineData(TipoDoValorDeResposta.Municipio, false, "{\"codigo\":\"2927408\",\"rotulo\":\"Salvador\"}", false)]
    [InlineData(TipoDoValorDeResposta.Endereco, false, "{\"cep\":\"68500000\",\"cidade\":{\"codigoIbge\":\"1504208\",\"nome\":\"Marabá\",\"uf\":\"PA\"}}", true)]
    [InlineData(TipoDoValorDeResposta.Endereco, false, "{\"cep\":\"68500000\",\"campoDesconhecido\":\"x\"}", false)]
    public void Aceita_SoValorDoTipo(TipoDoValorDeResposta tipo, bool multivalorado, string json, bool aceito)
    {
        DefinicaoDaResposta definicao = new(tipo, multivalorado, Identificador: false);

        definicao.Aceita(JsonSerializer.Deserialize<JsonElement>(json)).Should().Be(aceito);
    }

    [Fact(DisplayName = "O endereço é gravado com o CEP só com os dígitos; o restante fica como veio")]
    public void NaFormaCanonica_Endereco_GravaOCepSemMascara()
    {
        DefinicaoDaResposta definicao = new(TipoDoValorDeResposta.Endereco, Multivalorado: false, Identificador: false);
        JsonElement mascarado = JsonSerializer.Deserialize<JsonElement>(
            "{\"cep\":\"68500-000\",\"logradouro\":\"Rua Teste\",\"cidade\":{\"codigoIbge\":\"1504208\",\"nome\":\"Marabá\",\"uf\":\"PA\"}}");

        JsonElement canonico = definicao.NaFormaCanonica(mascarado);

        canonico.GetProperty("cep").GetString().Should().Be("68500000");
        canonico.GetProperty("logradouro").GetString().Should().Be("Rua Teste");
        canonico.GetProperty("cidade").GetProperty("codigoIbge").GetString().Should().Be("1504208");
    }

    [Theory]
    [InlineData("68500000")]
    [InlineData("invalido")]
    public void NaFormaCanonica_EnderecoComComponentesOmitidos_IgualaFormaReidratada(string cep)
    {
        DefinicaoDaResposta definicao = new(TipoDoValorDeResposta.Endereco, Multivalorado: false, Identificador: false);
        JsonElement enviado = JsonSerializer.SerializeToElement(new { cep, cidade = new { codigoIbge = "1504208", uf = "PA" } });
        JsonElement canonico = definicao.NaFormaCanonica(enviado);
        EnderecoDeclarado.TentarLer(canonico, out EnderecoDeclarado endereco).Should().BeTrue();

        canonico.GetRawText().Should().Be(endereco.ParaJson().GetRawText());
        canonico.GetProperty("cep").GetString().Should().Be(cep);
    }

    [Fact(DisplayName = "Código acima do tamanho de uma opção é recusado; texto livre longo, não")]
    public void Codigo_AcimaDoTamanhoDeUmaOpcao_Recusado()
    {
        JsonElement longo = JsonSerializer.SerializeToElement(new string('A', 61));

        new DefinicaoDaResposta(TipoDoValorDeResposta.Opcao, Multivalorado: false, Identificador: false).Aceita(longo).Should().BeFalse();
        new DefinicaoDaResposta(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: false).Aceita(longo).Should().BeTrue();
    }

    [Fact(DisplayName = "O endereço lido volta na mesma forma que o formulário envia")]
    public void Endereco_IdaEVolta_PreservaComponentes()
    {
        JsonElement enviado = JsonSerializer.Deserialize<JsonElement>(
            "{\"cep\":\"68500000\",\"logradouro\":\"Folha 31\",\"cidade\":{\"codigoIbge\":\"1504208\",\"nome\":\"Marabá\",\"uf\":\"PA\"},\"origem\":\"geo-api\"}");

        EnderecoDeclarado.TentarLer(enviado, out EnderecoDeclarado endereco).Should().BeTrue();
        JsonElement devolvido = endereco.ParaJson();

        devolvido.GetProperty("cidade").GetProperty("codigoIbge").GetString().Should().Be("1504208");
        devolvido.GetProperty("logradouro").GetString().Should().Be("Folha 31");
        devolvido.GetProperty("origem").GetString().Should().Be("geo-api");
    }
}

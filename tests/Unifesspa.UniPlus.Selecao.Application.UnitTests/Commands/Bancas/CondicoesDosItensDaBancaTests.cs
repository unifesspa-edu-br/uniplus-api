namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class CondicoesDosItensDaBancaTests
{
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData("{\"chave\":\"a\",\"texto\":\"Texto\"}", null)]
    [InlineData("{\"chave\":\"a\",\"texto\":\"Texto\",\"condicoes\":null}", null)]
    [InlineData("{\"chave\":\"a\",\"texto\":\"Texto\",\"condicoes\":[[{\"dado\":\"renda\",\"operador\":\"IGUAL\",\"valor\":1}]]}", 1)]
    public void EntradaELeitura_PreservamCondicoes(string json, int? quantidade)
    {
        ItemDeConferenciaInput entrada = JsonSerializer.Deserialize<ItemDeConferenciaInput>(json, Opcoes)!;
        Result<IReadOnlyList<ItemDeConferencia>> resultado = ModalidadesDaConvocacaoLidas.ResolverItens([entrada], "banca");
        resultado.IsSuccess.Should().BeTrue();
        ItemDeConferenciaDto leitura = ProjecaoDosItensDeConferencia.De(resultado.Value!)!.Single();
        (leitura.Condicoes?.Count).Should().Be(quantidade);
        string resposta = JsonSerializer.Serialize(leitura, Opcoes);
        ItemDeConferenciaInput reenviada = JsonSerializer.Deserialize<ItemDeConferenciaInput>(resposta, Opcoes)!;
        (reenviada.Condicoes?.Count).Should().Be(quantidade);
    }

    [Fact]
    public void Entrada_CondicoesVazias_RecusaNoCampo()
    {
        const string json = "{\"chave\":\"a\",\"texto\":\"Texto\",\"condicoes\":[]}";
        ItemDeConferenciaInput entrada = JsonSerializer.Deserialize<ItemDeConferenciaInput>(json, Opcoes)!;
        FieldError recusa = ModalidadesDaConvocacaoLidas.ResolverItens([entrada], "banca").Errors.Should().ContainSingle().Which;
        recusa.Field.Should().Be("banca.itensDeConferencia[0].condicoes");
        recusa.Error.Code.Should().Be("ClausulaDnf.ClausulaVazia");
    }

    [Fact]
    public void Leitura_Alternativas_PreservaComparacaoParaReenvio()
    {
        const string json = "{\"chave\":\"a\",\"texto\":\"Texto\",\"condicoes\":[[{\"dado\":\"renda\",\"operador\":\"IGUAL\",\"valor\":1}]]}";
        ItemDeConferenciaInput entrada = JsonSerializer.Deserialize<ItemDeConferenciaInput>(json, Opcoes)!;
        Result<IReadOnlyList<ItemDeConferencia>> resultado = ModalidadesDaConvocacaoLidas.ResolverItens([entrada], "banca");
        ItemDeConferenciaDto leitura = ProjecaoDosItensDeConferencia.De(resultado.Value!)!.Single();
        string resposta = JsonSerializer.Serialize(leitura, Opcoes);
        using JsonDocument documento = JsonDocument.Parse(resposta);
        JsonElement comparacao = documento.RootElement.GetProperty("condicoes")[0][0];
        comparacao.GetProperty("dado").GetString().Should().Be("renda");
        comparacao.GetProperty("operador").GetString().Should().Be("IGUAL");
        comparacao.GetProperty("valor").GetInt64().Should().Be(1);
    }

    [Fact]
    public void CondicoesInvalidas_AcumulamComChaveInvalida()
    {
        const string json = "{\"chave\":\"Invalida\",\"texto\":\"Texto\",\"condicoes\":[[],[{\"dado\":\"renda\",\"operador\":\"IGUAL\",\"valor\":1.2}]]}";
        ItemDeConferenciaInput entrada = JsonSerializer.Deserialize<ItemDeConferenciaInput>(json, Opcoes)!;
        Result<IReadOnlyList<ItemDeConferencia>> resultado = ModalidadesDaConvocacaoLidas.ResolverItens([entrada], "fases[0].bancasRequeridas[0]");
        resultado.Errors.Select(static erro => erro.Field).Should().Equal(
            "fases[0].bancasRequeridas[0].itensDeConferencia[0].chave",
            "fases[0].bancasRequeridas[0].itensDeConferencia[0].condicoes[0]",
            "fases[0].bancasRequeridas[0].itensDeConferencia[0].condicoes[1][0].valor");
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.PreAnalise;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SituacaoDoItemPedidoTests
{
    private const string Mae = "01a12693-0000-7000-8000-0000000000a1";

    [Theory]
    [InlineData(null, false, SituacaoDoPedidoDeReenvio.Aberto)]
    [InlineData(null, true, SituacaoDoPedidoDeReenvio.PrazoEncerrado)]
    [InlineData((byte)1, false, SituacaoDoPedidoDeReenvio.Aberto)]
    [InlineData((byte)1, true, SituacaoDoPedidoDeReenvio.PrazoEncerrado)]
    [InlineData((byte)2, false, SituacaoDoPedidoDeReenvio.AlteradoNoFormulario)]
    [InlineData((byte)2, true, SituacaoDoPedidoDeReenvio.AlteradoNoFormulario)]
    public void De_SoOConteudoDiferenteEnviadoDepoisAtendeAoPedido(
        byte? enviadoDepois, bool prazoEncerrado, SituacaoDoPedidoDeReenvio esperada) =>
        SituacaoDoItemPedido.De([1], enviadoDepois is { } resumo ? [resumo] : null, prazoEncerrado).Should().Be(esperada);

    [Theory]
    [InlineData("NOME", null, "\"Ana\"")]
    [InlineData("IDENTIDADE_GENERO", null, "\"mulher\"")]
    [InlineData("RENDA", Mae, "\"100\"")]
    [InlineData("IDENTIDADE_GENERO", Mae, "\"mulher\"")]
    [InlineData("NOME", Mae, null)]
    public void DaResposta_AlcancaADaPessoaCandidataEADeQuemFazParteDaFamilia(string dado, string? ocorrencia, string? esperado)
    {
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
                OpcoesDeCursoDaInscricao.Reidratar(null, null),
                Valores(("NOME", "Ana")),
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>
                {
                    ["FAMILIA"] = [new(Mae, Valores(("RENDA", "100"), ("IDENTIDADE_GENERO", "mulher")))],
                },
                [])
            .ComRespostasSensiveis(Valores(("IDENTIDADE_GENERO", "mulher")));

        ConteudoDoItemPedido.DaResposta(preenchimento, new(null, dado, ocorrencia)).Should().Be(esperado);
    }

    [Fact(DisplayName = "As mesmas escolhas em outra ordem são a mesma resposta; escolher outra opção não é")]
    public void DaResposta_EscolhasEmOutraOrdem_NaoContam()
    {
        string? conferida = Escolhidas("a", "b");

        Escolhidas("b", "a").Should().Be(conferida);
        Escolhidas("a", "c").Should().NotBe(conferida);
    }

    [Fact]
    public void DaResposta_IdentificadorRepetidoEmGrupos_LeRespostaDoGrupoDoDado()
    {
        string? conferida = RespostaEmGrupos("primeira", "100");

        conferida.Should().Be("\"100\"");
        RespostaEmGrupos("outra", "100").Should().Be(conferida);
        RespostaEmGrupos("primeira", "200").Should().NotBe(conferida);
    }

    private static string? RespostaEmGrupos(string outraResposta, string renda) => ConteudoDoItemPedido.DaResposta(
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>
            {
                ["PRIMEIRO"] = [new(Mae, Valores(("OUTRO_DADO", outraResposta)))],
                ["SEGUNDO"] = [new(Mae, Valores(("RENDA", renda)))],
            }, []),
        new(null, "RENDA", Mae));

    private static string? Escolhidas(params string[] opcoes) => ConteudoDoItemPedido.DaResposta(
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement> { ["OPCOES"] = JsonSerializer.SerializeToElement(opcoes) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new(null, "OPCOES", null));

    private static Dictionary<string, JsonElement> Valores(params (string Dado, string Valor)[] valores) =>
        valores.ToDictionary(static v => v.Dado, static v => JsonSerializer.SerializeToElement(v.Valor), StringComparer.Ordinal);
}

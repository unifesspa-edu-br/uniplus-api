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

    private static readonly Guid Exigencia = Guid.CreateVersion7();
    private static readonly ItemDoPedido Documento = new(Exigencia, null, null);
    private static readonly ItemDoPedido Nome = new(null, "NOME_DA_MAE", null);
    private static readonly ItemDoPedido RendaDaMae = new(null, "RENDA", Mae);

    [Theory]
    [InlineData('a', false, SituacaoDoPedidoDeReenvio.Aberto)]
    [InlineData('a', true, SituacaoDoPedidoDeReenvio.PrazoEncerrado)]
    [InlineData('b', false, SituacaoDoPedidoDeReenvio.AlteradoNoFormulario)]
    [InlineData('b', true, SituacaoDoPedidoDeReenvio.AlteradoNoFormulario)]
    public void De_DocumentoDepoisDoNovoEnvio_SoOConteudoDiferenteAtendeAoPedido(
        char resumo, bool prazoEncerrado, SituacaoDoPedidoDeReenvio esperada) =>
        SituacaoDoItemPedido.De(Documento, Enviado('a', "Ana", "100"), Enviado(resumo, "Outra", "200"), prazoEncerrado)
            .Should().Be(esperada);

    [Theory]
    [InlineData("Ana", "100", SituacaoDoPedidoDeReenvio.Aberto, SituacaoDoPedidoDeReenvio.Aberto)]
    [InlineData("Ana Maria", "100", SituacaoDoPedidoDeReenvio.AlteradoNoFormulario, SituacaoDoPedidoDeReenvio.Aberto)]
    [InlineData("Ana", "250", SituacaoDoPedidoDeReenvio.Aberto, SituacaoDoPedidoDeReenvio.AlteradoNoFormulario)]
    public void De_DadoDoCandidatoEDoIntegrante_ComparaCadaUmPeloSeuValor(
        string nome, string renda, SituacaoDoPedidoDeReenvio doNome, SituacaoDoPedidoDeReenvio daRenda)
    {
        ComprovanteInscricao conferido = Enviado('a', "Ana", "100");
        ComprovanteInscricao posterior = Enviado('a', nome, renda);

        SituacaoDoItemPedido.De(Nome, conferido, posterior, prazoEncerrado: false).Should().Be(doNome);
        SituacaoDoItemPedido.De(RendaDaMae, conferido, posterior, prazoEncerrado: false).Should().Be(daRenda);
    }

    [Fact]
    public void De_ItemQueNenhumEnvioTrazia_QualquerEnvioDeleAtendeAoPedido()
    {
        SituacaoDoItemPedido.De(Documento, null, null, prazoEncerrado: false).Should().Be(SituacaoDoPedidoDeReenvio.Aberto);
        SituacaoDoItemPedido.De(Documento, null, Enviado('a', "Ana", "100"), prazoEncerrado: false)
            .Should().Be(SituacaoDoPedidoDeReenvio.AlteradoNoFormulario);
    }

    private static ComprovanteInscricao Enviado(char resumo, string nomeDaMae, string renda) => ComprovanteInscricao.Emitir(
        Guid.CreateVersion7(), "00000001", new DateTimeOffset(2026, 2, 3, 12, 0, 0, TimeSpan.Zero),
        PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null),
            Valores(("NOME_DA_MAE", nomeDaMae)),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { ["FAMILIA"] = [new(Mae, Valores(("RENDA", renda)))] },
            []),
        new Dictionary<string, JsonElement>(),
        [new(Exigencia, "RG", "Documento de identidade", true, "SATISFEITA", null, null, [new(new string(resumo, 64), 10, "PDF")])],
        ModalidadesDoEnvio.DoComprovante(null, null));

    private static Dictionary<string, JsonElement> Valores(params (string Dado, string Valor)[] valores) =>
        valores.ToDictionary(static v => v.Dado, static v => JsonSerializer.SerializeToElement(v.Valor), StringComparer.Ordinal);
}

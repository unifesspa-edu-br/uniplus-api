namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class MudancaDoPreenchimentoPublicadoNaRetificacaoEndpointTests(CascadingFixture fixture)
{
    private const string CodigoDaRecusa = "uniplus.selecao.retificacao.preenchimento_das_vagas_com_resultado_da_classificacao_nao_muda";

    [Fact(DisplayName = "Antes do resultado da classificação, a retificação muda o preenchimento e preserva as ofertas e a versão anterior")]
    public async Task Enviar_SemResultadoDaClassificacao_PublicaNovoPreenchimentoEPreservaAAnterior()
    {
        ProcessoComResultadosPreliminares processo = await CriarProcessoAsync(nameof(Enviar_SemResultadoDaClassificacao_PublicaNovoPreenchimentoEPreservaAAnterior));
        VersaoConfiguracao anterior = (await VersoesEmOrdemAsync(fixture, processo.ProcessoId)).Single();
        PedidoDaRetificacaoComCiclosNovos pedido = await PedidoComOrdemAlteradaAsync(processo);

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await ConferirVersoesAsync(processo, anterior);
    }

    [Fact(DisplayName = "Depois do resultado preliminar da classificação, a retificação do preenchimento é recusada sem gravar")]
    public async Task Enviar_ComResultadoDaClassificacao_RecusaNoCampoAlteradoSemGravar()
    {
        ProcessoComResultadosPreliminares processo = await CriarProcessoAsync(nameof(Enviar_ComResultadoDaClassificacao_RecusaNoCampoAlteradoSemGravar));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaEtapa);
        PedidoDaRetificacaoComCiclosNovos pedido = await PedidoComOrdemAlteradaAsync(processo);
        EstadoGravadoDoProcesso antes = await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId);

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        await ConferirRecusaAsync(resposta);
        (await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId)).Should().BeEquivalentTo(antes);
    }

    [Theory]
    [InlineData(false, "uniplus.selecao.preenchimento_das_vagas.nao_declarado")]
    [InlineData(true, CodigoDaRecusa)]
    public async Task Enviar_EAnalisarOmissaoDoPreenchimento_RetornamAMesmaCausaSemGravar(bool publicarResultado, string codigo)
    {
        ProcessoComResultadosPreliminares processo = await CriarProcessoAsync($"{nameof(Enviar_EAnalisarOmissaoDoPreenchimento_RetornamAMesmaCausaSemGravar)}_{publicarResultado}");
        if (publicarResultado) await processo.PublicarOItemAsync(processo.Itens.PreliminarDaEtapa);
        PedidoDaRetificacaoComCiclosNovos pedido = await PedidoDaRetificacaoComCiclosNovos.DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0);
        pedido.Corpo["configuracao"]!.AsObject().Remove("preenchimentoDasVagas").Should().BeTrue();
        EstadoGravadoDoProcesso antes = await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId);
        await ConferirAnaliseDaOmissaoAsync(processo, pedido, codigo, publicarResultado);
        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Causas.Select(causa => (causa.Codigo, causa.Campo)).Should().Equal((codigo, "/preenchimentoDasVagas"));
        (await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId)).Should().BeEquivalentTo(antes);
    }

    private static async Task ConferirAnaliseDaOmissaoAsync(ProcessoComResultadosPreliminares processo, PedidoDaRetificacaoComCiclosNovos pedido, string codigo, bool publicouResultado)
    {
        using HttpRequestMessage requisicao = PedidoDeAnaliseDeTeste.Pedido(processo.ProcessoId, pedido.Corpo["configuracao"]!.AsObject(), pedido.ETag);
        using HttpResponseMessage resposta = await processo.Client.SendAsync(requisicao);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        JsonElement erro = corpo.GetProperty("errors").EnumerateArray().Should().ContainSingle().Which;
        erro.GetProperty("code").GetString().Should().Be(codigo);
        erro.GetProperty("field").GetString().Should().Be("/preenchimentoDasVagas");
        if (publicouResultado) erro.GetProperty("message").GetString().Should().Be(
            "A publicação do resultado da classificação já foi registrada. Reenvie o preenchimento integral como está na versão publicada.");
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Causas.Select(causa => (causa.Codigo, causa.Campo)).Should().Equal(
            (CodigoDaRecusa, "/preenchimentoDasVagas/ordemDeOcupacao/0"),
            (CodigoDaRecusa, "/preenchimentoDasVagas/ordemDeOcupacao/1"));
    }

    private Task<ProcessoComResultadosPreliminares> CriarProcessoAsync(string nome) =>
        ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nome, comPreenchimentoAlteravel: true);

    private static async Task<PedidoDaRetificacaoComCiclosNovos> PedidoComOrdemAlteradaAsync(ProcessoComResultadosPreliminares processo)
    {
        PedidoDaRetificacaoComCiclosNovos pedido = await PedidoDaRetificacaoComCiclosNovos.DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0);
        JsonObject preenchimento = pedido.Corpo["configuracao"]!["preenchimentoDasVagas"]!.AsObject();
        preenchimento["ordemDeOcupacao"]!.AsArray().Select(item => item!.GetValue<string>()).Should().Equal("AC", "AC_PCD");
        preenchimento["ordemDeOcupacao"] = new JsonArray("AC_PCD", "AC");
        return pedido;
    }

    private async Task ConferirVersoesAsync(ProcessoComResultadosPreliminares processo, VersaoConfiguracao anterior)
    {
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, processo.ProcessoId);
        versoes.Should().HaveCount(2);
        versoes[0].ConfiguracaoCongeladaCanonica.Should().Equal(anterior.ConfiguracaoCongeladaCanonica);
        versoes[0].HashConfiguracao.Should().Be(anterior.HashConfiguracao);
        Convert.ToHexStringLower(SHA256.HashData(versoes[0].ConfiguracaoCongeladaCanonica)).Should().Be(anterior.HashConfiguracao);
        ConferirConfiguracoes(versoes[0], versoes[1]);
    }

    private static void ConferirConfiguracoes(VersaoConfiguracao anterior, VersaoConfiguracao nova)
    {
        JsonNode registroAnterior = JsonNode.Parse(anterior.ConfiguracaoCongelada)!;
        JsonNode registroNovo = JsonNode.Parse(nova.ConfiguracaoCongelada)!;
        registroNovo["preenchimentoDasVagas"]!["ordemDeOcupacao"]!.AsArray()
            .Select(item => item!.GetValue<string>()).Should().Equal("AC_PCD", "AC");
        foreach (string campo in new[] { "distribuicao", "modalidades", "vagas", "ofertas" })
        {
            registroAnterior[campo]!.AsArray().Should().NotBeEmpty();
            JsonNode.DeepEquals(registroAnterior[campo], registroNovo[campo]).Should().BeTrue(campo);
        }
    }
}

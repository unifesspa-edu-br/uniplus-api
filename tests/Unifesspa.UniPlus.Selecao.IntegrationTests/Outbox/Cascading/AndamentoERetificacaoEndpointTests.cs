namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;

[Collection(CascadingCollection.Name)]
public sealed class AndamentoERetificacaoEndpointTests(CascadingFixture fixture)
{
    private const string CodigoDaRecusa = "uniplus.selecao.retificacao.fase_concluida_alterada";
    private const string ChaveDaFase = "fase_ensalamento";
    private static readonly DateTimeOffset Inicio = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Retificar_DefinitivoPublicado_RecusaAlteracaoDaFaseConcluida()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(Inicio.AddDays(4), comDefinitivo: true);
        await PublicarResultadosAsync(cenario);
        await ExigirAndamentoAsync(cenario, "fase_resultado_final", "CONCLUIDA");
        using HttpResponseMessage resposta = await RetificarAsync(cenario, "fase_resultado_final", 1);
        (await RecusaLida.DeAsync(resposta)).Codigos.Should().Contain(CodigoDaRecusa);
    }

    [Fact]
    public async Task Retificar_FaseEncerradaSemDefinitivo_RecusaAntecipacao()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(Inicio.AddDays(12));
        await ExigirAndamentoAsync(cenario, ChaveDaFase, "CONCLUIDA");
        using HttpResponseMessage resposta = await RetificarAsync(cenario, ChaveDaFase, -1);
        (await RecusaLida.DeAsync(resposta)).Codigos.Should().Contain(CodigoDaRecusa);
    }

    [Fact]
    public async Task Retificar_TerminoAntecipadoDeFaseEmAndamento_RecusaAntecipacao()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(Inicio.AddDays(4));
        await ExigirAndamentoAsync(cenario, ChaveDaFase, "EM_ANDAMENTO");
        using HttpResponseMessage resposta = await RetificarAsync(cenario, ChaveDaFase, -1);
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Codigos.Should().Contain("uniplus.selecao.retificacao.termino_de_fase_em_andamento_antecipado");
        recusa.Codigos.Should().NotContain(CodigoDaRecusa);
    }

    [Fact]
    public async Task Retificar_TerminoAntecipadoDeFasePorComecar_AceitaAntecipacao()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(Inicio.AddDays(-1));
        await ExigirAndamentoAsync(cenario, ChaveDaFase, "POR_COMECAR");
        using HttpResponseMessage resposta = await RetificarAsync(cenario, ChaveDaFase, -1);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Consultar_ProcessoComVariasFases_RetornaTodasNaOrdemDaConfiguracao()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(Inicio.AddDays(-1));
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        JsonArray fasesDaConfiguracao = configuracao["cronograma"]!["fases"]!.AsArray();
        JsonArray fasesDoAndamento = (await ConsultaDoAndamentoDeTeste.ConsultarAsync(cenario.Cliente, cenario.ProcessoId))["fases"]!.AsArray();
        fasesDaConfiguracao.Count.Should().BeGreaterThan(1);
        fasesDoAndamento.Select(IdentidadeDaFase).Should().Equal(fasesDaConfiguracao.Select(IdentidadeDaFase));
    }

    private static (string Chave, string TipoFaseCodigo) IdentidadeDaFase(JsonNode? fase) =>
        (fase!["chave"]!.GetValue<string>(), fase["tipoFaseCodigo"]!.GetValue<string>());

    [Fact]
    public async Task Consultar_FaseEncerradaProrrogada_VoltaAEstarEmAndamento()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(Inicio.AddDays(12));
        await ExigirAndamentoAsync(cenario, ChaveDaFase, "CONCLUIDA");
        using HttpResponseMessage resposta = await RetificarAsync(cenario, ChaveDaFase, 20);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (await ConsultaDoAndamentoDeTeste.ConsultarAsync(cenario.Cliente, cenario.ProcessoId))["numeroDaVersao"]!.GetValue<int>().Should().Be(2);
        await ExigirAndamentoAsync(cenario, ChaveDaFase, "EM_ANDAMENTO");
    }

    private Task<CenarioDaRetificacaoAtomica> CriarAsync(DateTimeOffset instante, bool comDefinitivo = false)
    {
        OpcoesDoProcessoSeletivoPublicavel opcoes = new()
        {
            Nome = $"Andamento das fases {Guid.CreateVersion7()}",
            OrdemDaFaseDeResultado = comDefinitivo ? 1 : 2,
            InicioDaFaseDeResultado = comDefinitivo ? null : Inicio.AddDays(40),
            FimDasInscricoes = comDefinitivo ? null : Inicio.AddDays(50),
            FasesAdicionais = [FaseDoCronogramaPublicavelDeTeste.Criar(
                FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("ENSALAMENTO"), comDefinitivo ? 2 : 1, Inicio, Inicio.AddDays(10))],
            ProdutosDaFase = comDefinitivo ? PublicarProdutoDoEditalEndpointTests.ProdutosDaHomologacao() : null,
        };
        return CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, opcoes, instante);
    }

    private static async Task ExigirAndamentoAsync(CenarioDaRetificacaoAtomica cenario, string chave, string esperado)
    {
        JsonObject documento = await ConsultaDoAndamentoDeTeste.ConsultarAsync(cenario.Cliente, cenario.ProcessoId);
        JsonNode fase = documento["fases"]!.AsArray().Single(item => item!["chave"]!.GetValue<string>() == chave)!;
        fase["andamento"]!["codigo"]!.GetValue<string>().Should().Be(esperado);
    }

    private static async Task<HttpResponseMessage> RetificarAsync(CenarioDaRetificacaoAtomica cenario, string chave, int dias)
    {
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        RetificacaoDeProcessoPublicadoDeTeste.MudarOFimDaFase(configuracao, chave, dias);
        Guid documento = await cenario.SemearDocumentoAsync();
        cenario.Relogio!.Advance(TimeSpan.FromSeconds(1));
        return await RetificacaoDeProcessoPublicadoDeTeste.EnviarComAConfiguracaoAsync(
            cenario.Cliente, cenario.ProcessoId, documento, configuracao, DateOnly.FromDateTime(cenario.Relogio.GetUtcNow().UtcDateTime));
    }

    private async Task PublicarResultadosAsync(CenarioDaRetificacaoAtomica cenario)
    {
        PublicarProdutoDoEditalEndpointTests.ItensDoTeste itens =
            await PublicarProdutoDoEditalEndpointTests.ConsultarPreliminarEDefinitivoAsync(cenario.Cliente, cenario.ProcessoId);
        foreach (Guid item in new[] { itens.Preliminar, itens.Definitivo })
        {
            if (item == itens.Definitivo) await PrazosDeRecursoNoBanco.AvancarAteOFimAsync(cenario.Relogio!, cenario.Servicos, cenario.ProcessoId);
            Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(fixture.Factory, cenario.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "lista.pdf");
            var opcoes = new PublicarProdutoDoEditalEndpointTests.OpcoesDaPublicacao { DataDoAto = "2026-12-05" };
            using HttpResponseMessage resposta = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(cenario.Cliente, cenario.ProcessoId, item, documento, opcoes);
            resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        }
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CenarioDeProcessoComDuasBancas;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;


[Collection(CascadingCollection.Name)]
public sealed class RetificacaoComRetiradaDeBancaTests(CascadingFixture fixture)
{
    private const string CodigoDaBancaComAto = "uniplus.selecao.retificacao.banca_com_ato_praticado_nao_sai";

    private readonly CenarioDeProcessoComDuasBancas _cenario = new(fixture);

    [Fact]
    public async Task Retificar_RetiradaDeBancaComDecisaoDeHomologacao_RecusaNaAnaliseENoEnvio()
    {
        (HttpClient cliente, Guid processo, _, _, Guid banca, JsonObject vigente, _) =
            await _cenario.PublicarComDuasBancasAsync(nameof(Retificar_RetiradaDeBancaComDecisaoDeHomologacao_RecusaNaAnaliseENoEnvio), tipoBancaRetirada: "BANCA_HOMOLOGACAO_INSCRICOES");
        await _cenario.RegistrarDecisaoAsync(processo, banca);
        JsonObject alterada = SemBancaRetirada(vigente);
        EstadoAntesDaRetificacao antes = await LerEstadoAntesDaRetificacaoAsync(cliente, processo);
        await ConferirAnaliseDaBancaAsync(cliente, processo, alterada, antes.Hash);
        await ConferirEstadoAposRecusaAsync(cliente, processo, antes);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterada, null);
        await ApoioDaComposicaoConcorrente.ConferirRecusaAsync(resposta, CodigoDaBancaComAto);
        await ConferirRecusasDaBancaAsync(resposta);
        await ConferirEstadoAposRecusaAsync(cliente, processo, antes);
    }

    [Fact]
    public async Task Retificar_RetiradaDeBancaComDecisaoEVersaoIlegivel_RecusaSemGravar()
    {
        (HttpClient cliente, Guid processo, _, _, Guid banca, JsonObject vigente, _) =
            await _cenario.PublicarComDuasBancasAsync(nameof(Retificar_RetiradaDeBancaComDecisaoEVersaoIlegivel_RecusaSemGravar), tipoBancaRetirada: "BANCA_HOMOLOGACAO_INSCRICOES");
        await _cenario.RegistrarDecisaoAsync(processo, banca);
        VersaoConfiguracao versao = await VersaoForaDaForma.TornarIlegivelAsync(fixture, processo);
        JsonObject alterada = SemBancaRetirada(vigente);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        EstadoGravadoDoProcesso antes = await EstadoGravadoDoProcesso.LerAsync(fixture.Factory, processo);
        List<IdentidadeDaBanca> bancas = await LerBancasAsync(processo);
        await ConferirVersaoIlegivelAsync(cliente, processo, documento, alterada, versao.ETag);
        (await EstadoGravadoDoProcesso.LerAsync(fixture.Factory, processo)).Should().BeEquivalentTo(antes);
        (await LerBancasAsync(processo)).Select(b => (b.Id, b.Chave.Valor, b.RetiradaNaVersao))
            .Should().BeEquivalentTo(bancas.Select(b => (b.Id, b.Chave.Valor, b.RetiradaNaVersao)));
    }

    private static async Task ConferirVersaoIlegivelAsync(HttpClient cliente, Guid processo, Guid documento, JsonObject alterada, string etag)
    {
        using HttpRequestMessage analise = PedidoDeAnaliseDeTeste.Pedido(processo, alterada, etag);
        using HttpResponseMessage respostaAnalise = await cliente.SendAsync(analise);
        respostaAnalise.StatusCode.Should().Be(HttpStatusCode.OK, await respostaAnalise.Content.ReadAsStringAsync());
        await ConferirRecusasDaVersaoIlegivelAsync(respostaAnalise);
        JsonObject corpo = CorpoDa(documento);
        corpo["configuracao"] = alterada;
        using HttpRequestMessage envio = EnvioUnicoDaRetificacaoDeTeste.PedidoCom(processo, corpo, etag, Guid.CreateVersion7().ToString("N"));
        using HttpResponseMessage resposta = await cliente.SendAsync(envio);
        await ApoioDaComposicaoConcorrente.ConferirRecusaAsync(resposta, CodigoDaBancaComAto);
        await ConferirRecusasDaVersaoIlegivelAsync(resposta);
    }

    private static async Task ConferirRecusasDaVersaoIlegivelAsync(HttpResponseMessage resposta)
    {
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        (string? Codigo, string? Campo)[] recusas = [.. corpo.GetProperty("errors").EnumerateArray().Select(erro =>
            (erro.GetProperty("code").GetString(), erro.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null))];
        recusas.Should().Equal(("uniplus.selecao.envelope_codec.envelope_malformado", null), (CodigoDaBancaComAto, "/cronograma/fases/1/bancasRequeridas"));
    }

    private static async Task ConferirAnaliseDaBancaAsync(HttpClient cliente, Guid processo, JsonObject alterada, string etag)
    {
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, alterada, etag);
        using HttpResponseMessage analise = await cliente.SendAsync(pedido);
        analise.StatusCode.Should().Be(HttpStatusCode.OK, await analise.Content.ReadAsStringAsync());
        await ConferirRecusasDaBancaAsync(analise);
    }

    private static async Task ConferirRecusasDaBancaAsync(HttpResponseMessage resposta)
    {
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        (string? Codigo, string? Campo)[] recusas = [.. corpo.GetProperty("errors").EnumerateArray().Select(erro =>
            (erro.GetProperty("code").GetString(), erro.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null))];
        recusas.Should().Equal((CodigoDaBancaComAto, "/cronograma/fases/1/bancasRequeridas"));
    }

    [Fact]
    public async Task Retificar_RetiradaDeBancaComDesignacaoDePessoa_RecusaSemGravar()
    {
        (HttpClient cliente, Guid processo, _, _, _, JsonObject vigente, _) = await _cenario.PublicarComDuasBancasAsync(nameof(Retificar_RetiradaDeBancaComDesignacaoDePessoa_RecusaSemGravar));
        Guid banca = ConferirBancasDaFase(vigente, BancaMantida, BancaRetirada)[1];
        await _cenario.DesignarPessoaAsync(processo, banca);
        JsonObject alterada = SemBancaRetirada(vigente);
        await ConferirRecusaSemGravacaoAsync(cliente, processo, alterada, ApoioDaComposicaoConcorrente.CodigoNaRespostaDaBancaComDesignacao);
    }

    [Fact]
    public async Task Retificar_RetiradaDeBancaEmFaseIniciada_Recusa()
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        OpcoesDoProcessoSeletivoPublicavel opcoes = CenarioDeProcessoComDuasBancas.ProcessoComAnteriorConcluivel(
            nameof(Retificar_RetiradaDeBancaEmFaseIniciada_Recusa), agora);
        await using CenarioDaRetificacaoAtomica cenario = await CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, opcoes, agora);
        JsonObject vigente = await AcrescentarFaseAsync(cenario);
        await _cenario.ConcluirFaseAnteriorAsync(cenario);
        await ConferirFaseEmAndamentoAsync(cenario.Cliente, cenario.ProcessoId);
        FakeTimeProvider relogio = cenario.Relogio ?? throw new InvalidOperationException("O cenário exige um relógio controlado.");
        await ConferirRecusaSemGravacaoAsync(cenario.Cliente, cenario.ProcessoId, SemBancaRetirada(vigente),
            "uniplus.selecao.retificacao.fase_em_andamento_alterada", DateOnly.FromDateTime(relogio.GetUtcNow().UtcDateTime));
    }

    private async Task<JsonObject> AcrescentarFaseAsync(CenarioDaRetificacaoAtomica cenario)
    {
        await _cenario.SemearCatalogosAsync();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        await _cenario.AcrescentarFaseComDuasBancasAsync(configuracao);
        await RetificarAsync(cenario.Cliente, cenario.ProcessoId, await cenario.SemearDocumentoAsync(), configuracao, "001/2026-R1");
        (JsonObject vigente, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        return vigente;
    }

    private static async Task ConferirFaseEmAndamentoAsync(HttpClient cliente, Guid processo)
    {
        JsonObject andamento = await ConsultaDoAndamentoDeTeste.ConsultarAsync(cliente, processo);
        JsonNode fase = andamento["fases"]!.AsArray()
            .Select(item => item ?? throw new InvalidOperationException("A fase não pode ser nula."))
            .Single(item => item["chave"]!.GetValue<string>() == Fase);
        fase["andamento"]!["codigo"]!.GetValue<string>().Should().Be("EM_ANDAMENTO");
    }

    [Fact]
    public async Task Retificar_BancaNovaComChaveDeBancaRetirada_Recusa()
    {
        (HttpClient cliente, Guid processo, _, _, _, JsonObject vigente, _) = await _cenario.PublicarComDuasBancasAsync(nameof(Retificar_BancaNovaComChaveDeBancaRetirada_Recusa));
        await _cenario.RetirarBancaAsync(cliente, processo, vigente);
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(3);
        JsonObject alterada = atual.DeepClone().AsObject();
        BancasDaFase(alterada).Add(NovaBanca(BancaRetirada));
        await ConferirRecusaSemGravacaoAsync(cliente, processo, alterada, "uniplus.selecao.documento_da_configuracao.chave_repetida");
    }

    private async Task ConferirRecusaSemGravacaoAsync(HttpClient cliente, Guid processo, JsonObject alterada, string codigo, DateOnly? dataDoAto = null)
    {
        EstadoAntesDaRetificacao antes = await LerEstadoAntesDaRetificacaoAsync(cliente, processo);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterada, dataDoAto);
        await ApoioDaComposicaoConcorrente.ConferirRecusaAsync(resposta, codigo);
        await ConferirEstadoAposRecusaAsync(cliente, processo, antes);
    }

    private async Task<EstadoAntesDaRetificacao> LerEstadoAntesDaRetificacaoAsync(HttpClient cliente, Guid processo)
    {
        (JsonObject vigente, string hash) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, processo);
        List<IdentidadeDaBanca> bancas = await LerBancasAsync(processo);
        int atos = await EstadoDaRetificacaoNoBanco.AtosDoProcessoAsync(fixture.Factory.Services, processo);
        return new(vigente, hash, versoes, bancas, atos);
    }

    private async Task ConferirEstadoAposRecusaAsync(HttpClient cliente, Guid processo, EstadoAntesDaRetificacao antes)
    {
        (JsonObject atual, string hashAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(atual, antes.Vigente).Should().BeTrue();
        hashAtual.Should().Be(antes.Hash);
        (await VersoesEmOrdemAsync(fixture, processo)).Select(versao => (versao.Id, versao.HashConfiguracao))
            .Should().Equal(antes.Versoes.Select(versao => (versao.Id, versao.HashConfiguracao)));
        (await LerBancasAsync(processo)).Select(banca => (banca.Id, banca.Chave.Valor, banca.RetiradaNaVersao))
            .Should().BeEquivalentTo(antes.Bancas.Select(banca => (banca.Id, banca.Chave.Valor, banca.RetiradaNaVersao)));
        (await EstadoDaRetificacaoNoBanco.AtosDoProcessoAsync(fixture.Factory.Services, processo)).Should().Be(antes.Atos);
    }

    private sealed record EstadoAntesDaRetificacao(JsonObject Vigente, string Hash,
        List<VersaoConfiguracao> Versoes, List<IdentidadeDaBanca> Bancas, int Atos);

    [Fact]
    public async Task Retificar_RetiradaDeUmaDasBancasDaFaseNaoIniciada_GravaNovaVersaoMarcandoARetirada()
    {
        (HttpClient cliente, Guid processo, _, _, _, JsonObject versaoDois, string hash) =
            await _cenario.PublicarComDuasBancasAsync(nameof(Retificar_RetiradaDeUmaDasBancasDaFaseNaoIniciada_GravaNovaVersaoMarcandoARetirada));
        Guid[] bancas = ConferirBancasDaFase(versaoDois, BancaMantida, BancaRetirada);
        List<IdentidadeDaBanca> antes = await LerBancasAsync(processo, bancas);
        string hashNoBanco = (await VersoesEmOrdemAsync(fixture, processo))[1].HashConfiguracao;
        await _cenario.RetirarBancaAsync(cliente, processo, versaoDois);
        await ConferirRetiradaAsync(cliente, processo, versaoDois, hash, hashNoBanco, bancas, antes);
    }

    private async Task ConferirRetiradaAsync(HttpClient cliente, Guid processo, JsonObject versaoDois, string hash, string hashNoBanco, Guid[] bancas, List<IdentidadeDaBanca> antes)
    {
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(3);
        ConferirBancasDaFase(atual, BancaMantida).Should().Equal(bancas[0]);
        (JsonObject antiga, string hashAntigo) = await ExportarVersaoDoisAsync(cliente, processo);
        JsonNode.DeepEquals(antiga, versaoDois).Should().BeTrue();
        hashAntigo.Should().Be(hash);
        ConferirBancasDaFase(antiga, BancaMantida, BancaRetirada).Should().Equal(bancas);
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, processo);
        versoes.Should().HaveCount(3);
        versoes[1].HashConfiguracao.Should().Be(hashNoBanco);
        ConferirBancasNoBanco(antes, await LerBancasAsync(processo, bancas));
    }

    private async Task<List<IdentidadeDaBanca>> LerBancasAsync(Guid processo, Guid[]? bancas = null)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await contexto.Set<IdentidadeDaBanca>().AsNoTracking()
            .Where(banca => banca.ProcessoSeletivoId == processo && (bancas == null || bancas.Contains(banca.Id))).ToListAsync();
    }

    private static void ConferirBancasNoBanco(List<IdentidadeDaBanca> antes, List<IdentidadeDaBanca> depois)
    {
        antes.Should().HaveCount(2);
        antes.Should().OnlyContain(banca => banca.RetiradaNaVersao == null);
        depois.Should().HaveCount(antes.Count);
        depois.Select(banca => banca.Id).Should().BeEquivalentTo(antes.Select(banca => banca.Id));
        depois.Single(banca => banca.Chave.Valor == BancaMantida).RetiradaNaVersao.Should().BeNull();
        depois.Single(banca => banca.Chave.Valor == BancaRetirada).RetiradaNaVersao.Should().Be(3);
    }
}

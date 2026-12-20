namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class MudancaDoPreenchimentoPublicado
{
    internal static async Task ConferirAsync(HttpClient cliente, IServiceProvider servicos, Guid processo)
    {
        VersaoConfiguracao anterior = await LerVersaoAsync(servicos, processo, 2);
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject original = configuracao.DeepClone().AsObject();
        InverterLinhas(configuracao);
        Guid documento = await RetificacaoAposAtualizacao.CriarDocumentoAsync(servicos, processo);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(documento, DateOnly.FromDateTime(InstanteDoRetrato.Valor.UtcDateTime));
        corpo["numero"] = "001/2026-R2";
        corpo["configuracao"] = configuracao;
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await ConferirVersoesAsync(servicos, processo, anterior, original, configuracao);
        await ConferirExportacaoAsync(cliente, processo, configuracao);
        await ConferirRecusaAposResultadoAsync(cliente, servicos, processo);
    }

    private static void InverterLinhas(JsonObject configuracao)
    {
        JsonArray linhas = configuracao["preenchimentoDasVagas"]!["quadroDeRemanejamento"]!.AsArray();
        JsonNode primeira = linhas[0]!.DeepClone();
        linhas[0] = linhas[1]!.DeepClone();
        linhas[1] = primeira;
    }

    private static async Task ConferirVersoesAsync(IServiceProvider servicos, Guid processo, VersaoConfiguracao anterior, JsonObject original, JsonObject alterada)
    {
        VersaoConfiguracao relida = await LerVersaoAsync(servicos, processo, 2);
        VersaoConfiguracao nova = await LerVersaoAsync(servicos, processo, 3);
        relida.ConfiguracaoCongeladaCanonica.Should().Equal(anterior.ConfiguracaoCongeladaCanonica);
        relida.HashConfiguracao.Should().Be(anterior.HashConfiguracao);
        ConferirResumo(relida);
        ConferirResumo(nova);
        ConferirConfiguracoes(relida, nova);
        JsonNode.DeepEquals(original["preenchimentoDasVagas"], alterada["preenchimentoDasVagas"]).Should().BeFalse();
    }

    private static void ConferirConfiguracoes(VersaoConfiguracao relida, VersaoConfiguracao nova)
    {
        JsonNode documentoAnterior = JsonNode.Parse(relida.ConfiguracaoCongeladaCanonica)!;
        JsonNode documentoNovo = JsonNode.Parse(nova.ConfiguracaoCongeladaCanonica)!;
        JsonNode.DeepEquals(documentoAnterior["preenchimentoDasVagas"], documentoNovo["preenchimentoDasVagas"]).Should().BeFalse();
        foreach (string campo in new[] { "distribuicao", "modalidades", "vagas", "ofertas" })
        {
            documentoAnterior[campo]!.AsArray().Should().NotBeEmpty();
            JsonNode.DeepEquals(documentoAnterior[campo], documentoNovo[campo]).Should().BeTrue(campo);
        }
    }

    private static void ConferirResumo(VersaoConfiguracao versao) =>
        Convert.ToHexStringLower(SHA256.HashData(versao.ConfiguracaoCongeladaCanonica)).Should().Be(versao.HashConfiguracao.Trim());

    private static async Task<VersaoConfiguracao> LerVersaoAsync(IServiceProvider servicos, Guid processo, int numero)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await banco.VersoesConfiguracao.AsNoTracking().SingleAsync(item => item.ProcessoSeletivoId == processo && item.NumeroVersao == numero);
    }

    private static async Task ConferirExportacaoAsync(HttpClient cliente, Guid processo, JsonObject alterada)
    {
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(atual["preenchimentoDasVagas"], alterada["preenchimentoDasVagas"]).Should().BeTrue();
    }

    private static async Task ConferirRecusaAposResultadoAsync(HttpClient cliente, IServiceProvider servicos, Guid processo)
    {
        Guid item = await IdentificarResultadoPreliminarAsync(cliente, processo);
        Guid documento = await CriarDocumentoDoResultadoAsync(servicos, processo);
        using HttpResponseMessage publicacao = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(cliente, processo, item, documento);
        publicacao.StatusCode.Should().Be(HttpStatusCode.Created, await publicacao.Content.ReadAsStringAsync());
        await ConferirRecusaAsync(cliente, servicos, processo);
    }

    private static async Task<Guid> IdentificarResultadoPreliminarAsync(HttpClient cliente, Guid processo)
    {
        JsonElement dados = await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(cliente, processo);
        return dados.GetProperty("fases").EnumerateArray().SelectMany(fase => fase.GetProperty("produtos").EnumerateArray())
            .Single(produto => produto.GetProperty("tipoCodigo").GetString() == "RESULTADO_CLASSIFICACAO"
                && produto.GetProperty("papel").GetProperty("codigo").GetString() == "PRELIMINAR").GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CriarDocumentoDoResultadoAsync(IServiceProvider servicos, Guid processo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TimeProvider relogio = escopo.ServiceProvider.GetRequiredService<TimeProvider>();
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processo, FinalidadeDoDocumento.DocumentoDeAto,
            "resultado.pdf", TiposDeMidiaDeArquivo.Pdf, relogio, TimeSpan.FromMinutes(15)).Value!;
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('d', 64), relogio).IsSuccess.Should().BeTrue();
        banco.DocumentosAPublicar.Add(documento);
        await banco.SaveChangesAsync();
        return documento.Id;
    }

    private static async Task ConferirRecusaAsync(HttpClient cliente, IServiceProvider servicos, Guid processo)
    {
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject alterada = original.DeepClone().AsObject();
        InverterLinhas(alterada);
        JsonObject corpo = await CriarPedidoDeRecusaAsync(servicos, processo, alterada);
        (int Versoes, int Atos, int Motivos) contagens = await RetificacaoAposAtualizacao.ContarRegistrosAsync(servicos, processo);
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.retificacao.preenchimento_das_vagas_com_resultado_da_classificacao_nao_muda");
        await ConferirEstadoAposRecusaAsync(cliente, servicos, processo, original, etag, contagens);
    }

    private static async Task ConferirEstadoAposRecusaAsync(HttpClient cliente, IServiceProvider servicos, Guid processo,
        JsonObject original, string etag, (int Versoes, int Atos, int Motivos) contagens)
    {
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(atual, original).Should().BeTrue();
        etagAtual.Should().Be(etag);
        (await RetificacaoAposAtualizacao.ContarRegistrosAsync(servicos, processo)).Should().Be(contagens);
        (await LerVersaoAsync(servicos, processo, 3)).HashConfiguracao.Should().Be(etag.Trim('"'));
    }

    private static async Task<JsonObject> CriarPedidoDeRecusaAsync(IServiceProvider servicos, Guid processo, JsonObject configuracao)
    {
        Guid documento = await RetificacaoAposAtualizacao.CriarDocumentoAsync(servicos, processo);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(documento, DateOnly.FromDateTime(InstanteDoRetrato.Valor.UtcDateTime));
        corpo["numero"] = "001/2026-R3";
        corpo["configuracao"] = configuracao;
        return corpo;
    }

}

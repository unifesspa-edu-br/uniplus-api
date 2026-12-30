namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class ColunasDoDocumentoDoResultadoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly WebApplicationFactory<HostAssemblyMarker> _host = DocumentoPelaRotaDeTeste.CriarHost(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, DocumentoPelaRotaDeTeste.Marlene);

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact(DisplayName = "O documento pronto informa as colunas de cada anexo e formato")]
    public async Task Obter_Pronto_InformaColunasDosQuatroArquivos()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid id = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);

        JsonElement documento = await rotas.ObterAsync(id);

        documento.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("PRONTO");
        JsonElement[] arquivos = Arquivos(documento);
        ConferirColunas(arquivos, "CLASSIFICACAO", "PDF", ["Posição", "Número de inscrição", "Nota final", "Modalidade da vaga", "Modalidade utilizada", "Situação", "Motivo"]);
        ConferirColunas(arquivos, "CLASSIFICACAO", "ODS", ["Curso", "Posição", "Número de inscrição", "Nota final", "Modalidade da vaga", "Modalidade utilizada", "Situação", "Motivo"]);
        ConferirColunas(arquivos, "LISTA_DE_ESPERA", "PDF", ["Modalidade", "Colocação", "Número de inscrição"]);
        ConferirColunas(arquivos, "LISTA_DE_ESPERA", "ODS", ["Curso", "Modalidade", "Colocação", "Número de inscrição"]);
    }

    [Fact(DisplayName = "O documento pronto de outro modelo não informa as colunas")]
    public async Task Obter_ModeloDiferente_MantemArquivosComColunasNulas()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        DateTimeOffset pedidoEm = DateTimeOffset.UtcNow;
        Guid id = await rotas.GravarEmGeracaoAsync(VersaoDoModeloDoDocumento.DaClassificacao - 1, pedidoEm - DocumentosDoResultadoDeTeste.PedidoEm);
        await rotas.TerminarAsync(id, SituacaoDoDocumentoDoResultado.Pronto, pedidoEm.AddMinutes(2));

        JsonElement documento = await rotas.ObterAsync(id);

        documento.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("PRONTO");
        JsonElement[] arquivos = Arquivos(documento);
        foreach (JsonElement arquivo in arquivos)
            arquivo.GetProperty("colunas").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static JsonElement[] Arquivos(JsonElement documento)
    {
        JsonElement[] arquivos = [.. documento.GetProperty("arquivos").EnumerateArray()];
        arquivos.Select(static arquivo => (Codigo(arquivo, "anexo"), Codigo(arquivo, "formato"))).Should().BeEquivalentTo(
            new (string?, string?)[]
            {
                ("CLASSIFICACAO", "PDF"), ("CLASSIFICACAO", "ODS"), ("LISTA_DE_ESPERA", "PDF"), ("LISTA_DE_ESPERA", "ODS"),
            });
        return arquivos;
    }

    private static void ConferirColunas(JsonElement[] arquivos, string anexo, string formato, string[] esperados)
    {
        JsonElement arquivo = arquivos.Single(arquivo => Codigo(arquivo, "anexo") == anexo && Codigo(arquivo, "formato") == formato);
        JsonElement[] colunas = [.. arquivo.GetProperty("colunas").EnumerateArray()];
        colunas.Select(static coluna => coluna.GetProperty("cabecalho").GetString()).Should().Equal(esperados);
        colunas.Where(static coluna => coluna.GetProperty("identificaPessoa").GetBoolean())
            .Select(static coluna => coluna.GetProperty("cabecalho").GetString()).Should().Equal("Número de inscrição");
        foreach (JsonElement coluna in colunas)
            coluna.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo("cabecalho", "identificaPessoa");
    }

    private static string? Codigo(JsonElement arquivo, string campo) => arquivo.GetProperty(campo).GetProperty("codigo").GetString();
}

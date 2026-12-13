namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

[CollectionDefinition("Geracao do retrato", DisableParallelization = true)]
public sealed class ColecaoDaGeracaoDoRetrato;

[Collection("Geracao do retrato")]
public sealed class GeradorDoRetratoDeAtualizacao
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Gerar_QuandoSolicitado_GravaRetratoDosDados()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("UNIPLUS_GERAR_RETRATO_DE_ATUALIZACAO")))
        {
            return;
        }

        string pasta = Environment.GetEnvironmentVariable("UNIPLUS_JSON_DOS_PROCESSOS")
            ?? throw new InvalidOperationException("Informe UNIPLUS_JSON_DOS_PROCESSOS.");
        await ConferirPeriodoAsync(Path.Combine(pasta, "psr-2027.configuracao.json"));
        await ConferirPeriodoAsync(Path.Combine(pasta, "medicina-2027.configuracao.json"));
        await PrepararProcessosAsync(pasta);
    }

    private static async Task PrepararProcessosAsync(string pasta)
    {
        CascadingFixture fixture = new();
        try
        {
            await fixture.InitializeAsync();
            await PrepararNoHostAsync(fixture, pasta);
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    private static async Task PrepararNoHostAsync(CascadingFixture fixture, string pasta)
    {
        TimeProvider relogio = new RelogioFixo(Instante);
        FakeConferenciaEnderecoGeo conferenciaDeEndereco = await CriarConferenciaDeEnderecoAsync(pasta);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(fixture, relogio, conferenciaDeEndereco);
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await TiposDeAtoSeeder.SemearAsync(host.Services);
        await CadastrosDoRetrato.SemearAsync(host.Services);
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture, cliente);
        await cenario.ConcederConfigurarEPublicarAsync(ImportaEPublicaOsProcessos.ContaDaPublicacao, UnidadesDeTeste.Ceps.OrigemId);
        (Guid Psr, Guid Medicina) processos = await ImportaEPublicaOsProcessos.ExecutarAsync(host.Services, cliente, relogio);
        using HttpClient candidato = host.CreateClient();
        await CriaInscricoesDoRetrato.ExecutarAsync(candidato, host.Services, processos);
        string destino = Environment.GetEnvironmentVariable("UNIPLUS_GERAR_RETRATO_DE_ATUALIZACAO")!;
        await DespejaDadosDoBanco.ExecutarAsync(fixture.ConnectionString, pasta, destino);
    }

    private static WebApplicationFactory<HostAssemblyMarker> CriarHost(CascadingFixture fixture, TimeProvider relogio, FakeConferenciaEnderecoGeo conferenciaDeEndereco) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.Configure<EncryptionOptions>(opcoes =>
            {
                opcoes.Provider = "local";
                opcoes.LocalKey = Convert.ToBase64String(new byte[32]);
            });
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(relogio));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(conferenciaDeEndereco));
        }));

    private static async Task<FakeConferenciaEnderecoGeo> CriarConferenciaDeEnderecoAsync(string pasta)
    {
        FakeConferenciaEnderecoGeo conferenciaDeEndereco = new FakeConferenciaEnderecoGeo()
            .ComMunicipio("1504208", "PA", "Marabá").ComCep("68500000", "1504208", "PA");
        foreach (string nome in new[] { "psr-2027.configuracao.json", "medicina-2027.configuracao.json" })
        {
            await using FileStream arquivo = File.OpenRead(Path.Combine(pasta, nome));
            using JsonDocument documento = await JsonDocument.ParseAsync(arquivo);
            foreach (JsonElement cidade in documento.RootElement.GetProperty("fada").GetProperty("municipios").EnumerateArray())
            {
                conferenciaDeEndereco.ComMunicipio(cidade.GetProperty("codigoIbge").GetString()!, cidade.GetProperty("uf").GetString()!, cidade.GetProperty("nome").GetString());
            }
        }
        return conferenciaDeEndereco;
    }

    private static async Task ConferirPeriodoAsync(string caminho)
    {
        await using FileStream arquivo = File.OpenRead(caminho);
        using JsonDocument documento = await JsonDocument.ParseAsync(arquivo);
        JsonElement fase = documento.RootElement.GetProperty("cronograma").GetProperty("fases")
            .EnumerateArray().Single(elemento => elemento.GetProperty("tipoFaseCodigo").GetString() == "INSCRICAO");
        DateTimeOffset inicio = fase.GetProperty("inicio").GetDateTimeOffset();
        DateTimeOffset fim = fase.GetProperty("fim").GetDateTimeOffset();
        if (Instante < inicio || Instante > fim)
        {
            throw new InvalidOperationException($"{Path.GetFileName(caminho)}: {Instante:O} está fora do período {inicio:O} a {fim:O}.");
        }
    }
}

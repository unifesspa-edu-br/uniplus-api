namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using JasperFx.CodeGeneration.Model;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.API;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure;
using Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices;
using Unifesspa.UniPlus.Selecao.Infrastructure.Geo;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class CodegenDasRespostasCifradasTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact]
    public async Task Handler_MemoriaDasDuasDependencias_UsaInstanciaDoEscopo()
    {
        Inscricao inscricao = await PrepararAsync();
        Inscricao outraInscricao = await PrepararAsync();
        using IHost host = CriarHost();
        await host.StartAsync();
        IMessageBus bus = host.Services.GetRequiredService<IMessageBus>();
        ResultadoDaConferencia primeira = await bus.InvokeAsync<ResultadoDaConferencia>(new ConferirMemoriasDaInscricao(inscricao.Id));
        ResultadoDaConferencia segunda = await bus.InvokeAsync<ResultadoDaConferencia>(new ConferirMemoriasDaInscricao(outraInscricao.Id));
        primeira.ConsultaUsouMemoria.Should().BeTrue();
        segunda.ConsultaUsouMemoria.Should().BeTrue();
        segunda.Memoria.Should().NotBeSameAs(primeira.Memoria);
        await ConferirCifraAsync(inscricao.Id);
        await ConferirCifraAsync(outraInscricao.Id);
        await host.StopAsync();
    }

    private async Task<Inscricao> PrepararAsync()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.ParaValidacao(
            OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(("DOCUMENTO_IDENTIFICACAO_NUMERO", "documento inicial")), SemGrupos(), []);
        inscricao.Salvar(preenchimento, Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await _cenario.GravarAsync(inscricao);
        return inscricao;
    }

    private async Task ConferirCifraAsync(Guid id)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        RespostaDaInscricaoRecord linha = await db.Set<RespostaDaInscricaoRecord>().AsNoTracking()
            .SingleAsync(r => r.InscricaoId == id && r.DadoCodigo == "DOCUMENTO_IDENTIFICACAO_NUMERO");
        linha.ValorCifrado.Should().Equal(ConferirMemoriasDaInscricaoHandler.CifraDaMemoria);
    }

    private IHost CriarHost() => Host.CreateDefaultBuilder()
        .ConfigureAppConfiguration(configuracao => configuracao.AddInMemoryCollection(ConfiguracaoObrigatoria()))
        .ConfigureServices(services =>
        {
            services.AddSelecaoInfrastructure();
            services.AdicionarServicoDeTeste(ServiceDescriptor.Scoped<UniPlusDbContext>(_ => _cenario.CriarDbContext()));
            services.AdicionarServicoDeTeste(ServiceDescriptor.Singleton<IUniPlusEncryptionService>(fixture.Encryption));
            services.AdicionarServicoDeTeste(ServiceDescriptor.Singleton<IUniPlusBlindIndexService>(fixture.BlindIndex));
            services.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(TimeProvider.System));
            services.TrocarServicoDeTeste(ServiceDescriptor.Scoped(_ => Substitute.For<IComprovanteDaInscricaoRepository>()));
            services.TrocarServicoDeTeste(ServiceDescriptor.Scoped(_ => Substitute.For<IDocumentoDaInscricaoRepository>()));
        })
        .UseWolverine(ConfigurarWolverine)
        .Build();

    private static Dictionary<string, string?> ConfiguracaoObrigatoria() => new()
    {
        [$"{ArquivosVerificadosOptions.SectionName}:BucketDeEnvio"] = "envio-teste",
        [$"{ArquivosVerificadosOptions.SectionName}:BucketDefinitivo"] = "definitivo-teste",
        [$"{ArquivosVerificadosOptions.SectionName}:AccessKey"] = "access-key-teste",
        [$"{ArquivosVerificadosOptions.SectionName}:SecretKey"] = "secret-key-teste",
        [$"{GeoOptions.SectionName}:BaseUrl"] = "https://geo.exemplo.test",
        [$"{LimiteDeConsultasDeContaOptions.SectionName}:Quantidade"] = "60",
        [$"{LimiteDeConsultasDeContaOptions.SectionName}:Duracao"] = "01:00:00",
    };

    private static void ConfigurarWolverine(WolverineOptions opcoes)
    {
        opcoes.Discovery.DisableConventionalDiscovery();
        opcoes.Discovery.IncludeType(typeof(ConferirMemoriasDaInscricaoHandler));
        opcoes.ServiceLocationPolicy = ServiceLocationPolicy.NotAllowed;
        SelecaoCodegenRegistration.ConfigurarCodegenWolverine(opcoes);
        opcoes.CodeGeneration.AlwaysUseServiceLocationFor<UniPlusDbContext>();
        opcoes.CodeGeneration.AlwaysUseServiceLocationFor<IUniPlusEncryptionService>();
        opcoes.CodeGeneration.AlwaysUseServiceLocationFor<IUniPlusBlindIndexService>();
        opcoes.CodeGeneration.AlwaysUseServiceLocationFor<TimeProvider>();
        opcoes.CodeGeneration.AlwaysUseServiceLocationFor<IComprovanteDaInscricaoRepository>();
        opcoes.CodeGeneration.AlwaysUseServiceLocationFor<IDocumentoDaInscricaoRepository>();
    }
}

public sealed record ConferirMemoriasDaInscricao(Guid Id);

public sealed record ResultadoDaConferencia(bool ConsultaUsouMemoria, RespostasCifradasLidas Memoria);

public static class ConferirMemoriasDaInscricaoHandler
{
    public static readonly byte[] CifraDaMemoria = [1, 2, 3];

    public static async Task<ResultadoDaConferencia> Handle(ConferirMemoriasDaInscricao comando, IInscricaoRepository repositorio,
        IConsultasDaInscricaoDoDono consultas, UniPlusDbContext db, RespostasCifradasLidas memoria)
    {
        ArgumentNullException.ThrowIfNull(comando);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(consultas);
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(memoria);
        Inscricao? inscricao = await consultas.ObterPorIdECpfEContaAsync(comando.Id, PersonasDeTeste.FernandaDrumond, "conta-1");
        bool consultaUsouMemoria = await TrocarCifraNaMemoriaAsync(comando, db, memoria);
        await repositorio.AtualizarAsync(inscricao!);
        await db.SaveChangesAsync();
        return new ResultadoDaConferencia(consultaUsouMemoria, memoria);
    }

    private static async Task<bool> TrocarCifraNaMemoriaAsync(ConferirMemoriasDaInscricao comando, UniPlusDbContext db, RespostasCifradasLidas memoria)
    {
        RespostaDaInscricaoRecord linha = await db.Set<RespostaDaInscricaoRecord>().AsNoTracking()
            .SingleAsync(r => r.InscricaoId == comando.Id && r.DadoCodigo == "DOCUMENTO_IDENTIFICACAO_NUMERO");
        JsonElement valor = JsonSerializer.SerializeToElement("documento inicial");
        bool encontrada = memoria.TentarReaproveitar(linha, null, valor, out byte[]? cifra) && cifra!.SequenceEqual(linha.ValorCifrado!);
        memoria.Guardar(linha, null, valor, CifraDaMemoria);
        return encontrada;
    }
}

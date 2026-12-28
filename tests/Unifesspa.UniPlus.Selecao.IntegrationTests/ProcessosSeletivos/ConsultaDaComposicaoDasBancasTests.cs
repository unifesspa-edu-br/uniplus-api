namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

public sealed class ConsultaDaComposicaoDasBancasTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly DateTimeOffset Instante = Inicio.AddDays(5);

    private static async Task<IReadOnlyDictionary<Guid, ResumoDaComposicaoDaBanca>> ResumirAsync(UniPlusDbContext contexto, params Guid[] bancas) =>
        await new ConsultaDaComposicaoDasBancas(contexto).ResumirAsync(bancas, Instante, CancellationToken.None);

    private static DesignacaoNaBanca Linha(Guid bancaId, TitularidadeNaBanca titularidade, DateTimeOffset de, DateTimeOffset? ate,
        string conta, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante) =>
        DesignacaoNaBanca.Criar(bancaId, new PessoaDaBanca("emissor", conta), titularidade, funcao, de, ate);

    private static DesignacaoNaBanca Registrada(CenarioDeDesignacaoParaAutorizacao cenario, DesignacaoNaBanca linha, DateTimeOffset instanteDoAto)
    {
        linha.Designar(cenario.PortariaId, cenario.VersaoId, Presidente, instanteDoAto);
        return linha;
    }

    private static async Task GravarAsync(CenarioDeDesignacaoParaAutorizacao cenario, params DesignacaoNaBanca[] linhas)
    {
        foreach (DesignacaoNaBanca registrada in linhas.Where(static linha => linha.PortariaId is not null))
        {
            await cenario.IncluirNaPortariaAsync(registrada.Pessoa);
        }

        cenario.Contexto.AddRange(linhas);
        await cenario.Contexto.SaveChangesAsync();
    }

    [Fact]
    public async Task BancaSemNenhumaLinha_FicaAusenteDoResultado()
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        (await ResumirAsync(contexto, Guid.CreateVersion7())).Should().BeEmpty();
    }

    [Fact]
    public async Task ListaVazia_DevolveVazioSemIrAoBanco()
    {
        ContadorDeConsultas contador = new();
        await using MonolitoDbContext contexto = ContextoComContador(contador);
        (await ResumirAsync(contexto)).Should().BeEmpty();
        contador.Consultas.Should().Be(0);
    }

    [Fact]
    public async Task SoRascunho_TemRascunhoESemDesignacaoNemIntegrantes()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        Guid banca = (await cenario.BancaDaEtapaAsync()).BancaId;
        await GravarAsync(cenario, Linha(banca, TitularidadeNaBanca.Titular, Inicio, null, "rascunho"));
        (await ResumirAsync(cenario.Contexto, banca))[banca].Should().Be(new ResumoDaComposicaoDaBanca(false, true, 0, 0));
    }

    [Fact]
    public async Task Vigente_ContaTitularesESuplentesSemDuplicarPresidenciaEVice()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        Guid banca = cenario.Banca.BancaId;
        await GravarAsync(cenario,
            Registrada(cenario, Linha(banca, TitularidadeNaBanca.Titular, Inicio, null, "titular"), Inicio),
            Registrada(cenario, Linha(banca, TitularidadeNaBanca.Suplente, Inicio, null, "suplente-1"), Inicio),
            Registrada(cenario, Linha(banca, TitularidadeNaBanca.Suplente, Inicio, null, "suplente-2"), Inicio));
        (await ResumirAsync(cenario.Contexto, banca))[banca].Should().Be(new ResumoDaComposicaoDaBanca(true, false, 3, 2));
    }

    [Fact]
    public async Task Futura_TemDesignacaoMasNaoContaComoVigente()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        Guid banca = (await cenario.BancaDaEtapaAsync()).BancaId;
        await GravarAsync(cenario, Registrada(cenario, Linha(banca, TitularidadeNaBanca.Titular, Instante.AddDays(3), null, "futura"), Inicio));
        (await ResumirAsync(cenario.Contexto, banca))[banca].Should().Be(new ResumoDaComposicaoDaBanca(true, false, 0, 0));
    }

    [Fact]
    public async Task Revogada_BancaFicaAusenteDoResultado()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        Guid banca = (await cenario.BancaDaEtapaAsync()).BancaId;
        DesignacaoNaBanca linha = Registrada(cenario, Linha(banca, TitularidadeNaBanca.Titular, Inicio, null, "revogada"), Inicio);
        linha.Revogar(Presidente, Inicio.AddDays(1)).IsSuccess.Should().BeTrue();
        await GravarAsync(cenario, linha);
        (await ResumirAsync(cenario.Contexto, banca)).Should().NotContainKey(banca);
    }

    [Fact]
    public async Task VariasBancas_UmaChamadaUmaConsultaSomente()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        Guid comTitular = (await cenario.BancaDaEtapaAsync()).BancaId;
        Guid comRascunho = cenario.Banca.BancaId;
        await GravarAsync(cenario,
            Registrada(cenario, Linha(comTitular, TitularidadeNaBanca.Titular, Inicio, null, "titular-a"), Inicio),
            Linha(comRascunho, TitularidadeNaBanca.Suplente, Inicio, null, "rascunho-b"));
        ContadorDeConsultas contador = new();
        await using MonolitoDbContext contexto = ContextoComContador(contador);
        IReadOnlyDictionary<Guid, ResumoDaComposicaoDaBanca> resumos = await ResumirAsync(contexto, comTitular, comRascunho, Guid.CreateVersion7());
        ConferirResumosDasVariasBancas(resumos, comTitular, comRascunho);
        contador.Consultas.Should().Be(1);
    }

    private static void ConferirResumosDasVariasBancas(IReadOnlyDictionary<Guid, ResumoDaComposicaoDaBanca> resumos, Guid comTitular, Guid comRascunho)
    {
        resumos.Keys.Should().BeEquivalentTo([comTitular, comRascunho]);
        resumos[comTitular].Should().Be(new ResumoDaComposicaoDaBanca(true, false, 1, 0));
        // A banca do cenário já tem presidência e vice vigentes; o rascunho acrescenta só a marca de montagem.
        resumos[comRascunho].Should().Be(new ResumoDaComposicaoDaBanca(true, true, 2, 0));
    }

    private MonolitoDbContext ContextoComContador(ContadorDeConsultas contador) =>
        new(new DbContextOptionsBuilder<MonolitoDbContext>().UseNpgsql(fixture.ConnectionString)
            .UseSnakeCaseNamingConvention().AddInterceptors(contador).Options);
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Diagnostics.Metrics;
using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
[Trait("Category", "Integration")]
public sealed class LeituraIsoladaDosPrazosNoBancoTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task Encerrar_ProcessosOcultos_NaoAlteraNemRegistraFalhaEEncerraVisivel()
    {
        CenarioDoEncerramentoDoPrazo[] cenarios = await PrepararAsync();
        await cenarios[1].EncerrarAsync(CenarioDoEncerramentoDoPrazo.Fim);
        Guid[] ocultos = await OcultarComRascunhoAsync(cenarios);
        await ConferirListaEEnviosAsync(cenarios, ocultos);
        string antes = await EstadoDosOcultosAsync(cenarios);
        using MedicaoDaFalha medicao = new();
        ILogger<LeituraIsoladaDosPrazos> logger = Substitute.For<ILogger<LeituraIsoladaDosPrazos>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        await ExecutarAsync(cenarios, medicao.Metricas, logger);
        (await EstadoDosOcultosAsync(cenarios)).Should().Be(antes);
        await ConferirVisivelAsync(cenarios[2]);
        medicao.Processos.Should().NotContain(id => ocultos.Contains(Guid.Parse(id!)));
        logger.ReceivedCalls().Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log))
            .Should().NotContain(c => ocultos.Any(id => c.GetArguments()[2]!.ToString()!.Contains(id.ToString(), StringComparison.Ordinal)));
    }

    private async Task ConferirListaEEnviosAsync(CenarioDoEncerramentoDoPrazo[] cenarios, Guid[] ocultos)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        IReadOnlyList<Guid> processos = await new EncerramentoDoPrazoRepository(db).ListarProcessosAsync(CancellationToken.None);
        processos.Should().NotContain(ocultos);
        Guid visivel = await db.Inscricoes.Where(i => i.Id == cenarios[2].InscricaoId).Select(i => i.ProcessoSeletivoId).SingleAsync();
        processos.Should().Contain(visivel);
        DateTimeOffset? pendente = await db.PreenchimentosDoFormulario.Where(p => p.Id == cenarios[0].PreenchimentoId).Select(p => p.PrazoEncerradoNoFim).SingleAsync();
        DateTimeOffset? encerrado = await db.PreenchimentosDoFormulario.Where(p => p.Id == cenarios[1].PreenchimentoId).Select(p => p.PrazoEncerradoNoFim).SingleAsync();
        pendente.Should().BeNull();
        encerrado.Should().Be(CenarioDoEncerramentoDoPrazo.Fim);
    }

    private async Task<Guid[]> OcultarComRascunhoAsync(CenarioDoEncerramentoDoPrazo[] cenarios)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        Guid[] inscricoes = [cenarios[0].InscricaoId, cenarios[1].InscricaoId];
        Guid[] processos = await db.Inscricoes.Where(i => inscricoes.Contains(i.Id)).Select(i => i.ProcessoSeletivoId).ToArrayAsync();
        Guid processoDoRascunho = await db.Inscricoes.Where(i => i.Id == cenarios[0].InscricaoId).Select(i => i.ProcessoSeletivoId).SingleAsync();
        Inscricao rascunho = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.KevinCarvalho, processoDoRascunho, "conta-rascunho");
        await new CenarioDaInscricaoGravada(fixture).GravarAsync(rascunho);
        (await db.PreenchimentosDoFormulario.AnyAsync(p => p.InscricaoId == rascunho.Id && p.Situacao == SituacaoDoPreenchimento.Rascunho)).Should().BeTrue();
        List<ProcessoSeletivo> encontrados = await db.ProcessosSeletivos.Where(p => processos.Contains(p.Id)).ToListAsync();
        foreach (ProcessoSeletivo processo in encontrados)
            processo.MarkAsDeleted("conta-da-equipe", CenarioDoEncerramentoDoPrazo.Fim);
        await db.SaveChangesAsync();
        return processos;
    }

    private async Task<string> EstadoDosOcultosAsync(CenarioDoEncerramentoDoPrazo[] cenarios)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        Guid[] ids = [cenarios[0].InscricaoId, cenarios[1].InscricaoId];
        Guid processo = await db.Inscricoes.Where(i => i.Id == ids[0]).Select(i => i.ProcessoSeletivoId).SingleAsync();
        Guid[] inscricoes = await db.Inscricoes.Where(i => ids.Contains(i.Id) || i.ProcessoSeletivoId == processo).Select(i => i.Id).ToArrayAsync();
        List<PreenchimentoDoFormularioRecord> preenchimentos = await db.PreenchimentosDoFormulario.Where(p => inscricoes.Contains(p.InscricaoId)).OrderBy(p => p.Id).ToListAsync();
        List<int> revisoes = await db.Inscricoes.Where(i => inscricoes.Contains(i.Id)).OrderBy(i => i.Id).Select(i => i.Revisao).ToListAsync();
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            preenchimentos,
            revisoes,
            arquivos = await db.ArquivosDaApresentacao
            .Where(a => inscricoes.Contains(a.InscricaoId)).OrderBy(a => a.Id).Select(a => new { a.Id, a.ApresentadoEm }).ToListAsync()
        });
    }

    private async Task ConferirVisivelAsync(CenarioDoEncerramentoDoPrazo cenario)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        DateTimeOffset? fim = await db.PreenchimentosDoFormulario.Where(p => p.Id == cenario.PreenchimentoId)
            .Select(p => p.PrazoEncerradoNoFim).SingleAsync();
        fim.Should().Be(CenarioDoEncerramentoDoPrazo.Fim);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Encerrar_ProcessoIlegivel_EncerraOsDemaisERetomaDepois(int posicao)
    {
        CenarioDoEncerramentoDoPrazo[] cenarios = await PrepararAsync();
        (Guid[] ordem, byte[] original) = await TornarIlegivelAsync(cenarios, posicao);
        using MedicaoDaFalha medicao = new();
        await ConferirFalhaERepararAsync(cenarios, ordem, posicao, original, medicao);
        await ExecutarAsync(cenarios, medicao.Metricas);
        await ConferirAsync(cenarios, null);
        await ConferirRepeticaoAsync(cenarios, medicao.Metricas);
    }

    private async Task ConferirFalhaERepararAsync(CenarioDoEncerramentoDoPrazo[] cenarios, Guid[] ordem, int posicao, byte[] original, MedicaoDaFalha medicao)
    {
        Guid processo = ordem[posicao];
        try
        {
            await ExecutarAsync(cenarios, medicao.Metricas, ordem: ordem);
            await ConferirAsync(cenarios, processo);
            medicao.Processos.Should().ContainSingle().Which.Should().Be(processo.ToString());
        }
        finally
        {
            await GravarConfiguracaoAsync(processo, original);
        }
    }

    private async Task<CenarioDoEncerramentoDoPrazo[]> PrepararAsync()
    {
        CenarioDoEncerramentoDoPrazo[] cenarios = [new(fixture), new(fixture), new(fixture)];
        foreach (CenarioDoEncerramentoDoPrazo cenario in cenarios)
        {
            await cenario.PrepararAsync();
            cenario.DefinirAgora(CenarioDoEncerramentoDoPrazo.Fim.AddDays(1));
        }
        return cenarios;
    }

    private async Task<(Guid[] Ordem, byte[] Original)> TornarIlegivelAsync(CenarioDoEncerramentoDoPrazo[] cenarios, int posicao)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        Guid[] inscricoes = [.. cenarios.Select(c => c.InscricaoId)];
        Guid[] ordem = await db.Inscricoes.Where(i => inscricoes.Contains(i.Id)).Select(i => i.ProcessoSeletivoId).ToArrayAsync();
        Guid processo = ordem[posicao];
        VersaoConfiguracao versao = await db.VersoesConfiguracao.SingleAsync(v => v.ProcessoSeletivoId == processo);
        byte[] original = versao.ConfiguracaoCongeladaCanonica;
        await GravarConfiguracaoAsync(processo, Encoding.UTF8.GetBytes("{}"));
        return (ordem, original);
    }

    private async Task GravarConfiguracaoAsync(Guid processo, byte[] conteudo)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.versoes_configuracao SET bytes_da_configuracao = {conteudo} WHERE processo_seletivo_id = {processo}");
        await transacao.CommitAsync();
    }

    private async Task ExecutarAsync(CenarioDoEncerramentoDoPrazo[] cenarios, MetricasDasFalhasDeLeituraDosPrazos metricas,
        ILogger<LeituraIsoladaDosPrazos>? logger = null, Guid[]? ordem = null)
    {
        using ServiceProvider servicos = CriarServicos();
        LeituraIsoladaDosPrazos leitura = new(servicos.GetRequiredService<IServiceScopeFactory>(), metricas, logger ?? NullLogger<LeituraIsoladaDosPrazos>.Instance);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        IEncerramentoDoPrazoRepository repositorio = CriarRepositorio(db, ordem);
        (_, IEnumerable<object> mensagens) = await EncerrarPrazosVencidosCommandHandler.Handle(new(), repositorio, leitura,
            Options.Create(new EncerramentoDoPrazoOptions()), new FakeTimeProvider(CenarioDoEncerramentoDoPrazo.Fim.AddDays(1)), CancellationToken.None);
        foreach (EncerrarPrazoDoPreenchimentoCommand comando in mensagens.OfType<EncerrarPrazoDoPreenchimentoCommand>())
        {
            CenarioDoEncerramentoDoPrazo? cenario = cenarios.SingleOrDefault(c => c.PreenchimentoId == comando.PreenchimentoId);
            if (cenario is not null)
                await cenario.EncerrarAsync(comando.Fim);
        }
    }

    private static IEncerramentoDoPrazoRepository CriarRepositorio(UniPlusDbContext db, Guid[]? ordem)
    {
        if (ordem is null)
            return new EncerramentoDoPrazoRepository(db);
        IEncerramentoDoPrazoRepository repositorio = Substitute.For<IEncerramentoDoPrazoRepository>();
        repositorio.ListarProcessosAsync(Arg.Any<CancellationToken>()).Returns(ordem);
        return repositorio;
    }

    private ServiceProvider CriarServicos()
    {
        ServiceCollection servicos = new();
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Scoped(_ => fixture.CreateDbContext()));
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Scoped(sp => new EncerramentoDoPrazoRepository(sp.GetRequiredService<UniPlusDbContext>())));
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Scoped(sp => new PrazosAEncerrarDoProcesso(
            new PrazoDoFormularioResolver(ProcessoSeletivoRepositoryDeTeste.Criar(sp.GetRequiredService<UniPlusDbContext>()), CenarioDeInscricaoPublicada.RegistroCodecs),
            sp.GetRequiredService<EncerramentoDoPrazoRepository>())));
        return servicos.BuildServiceProvider();
    }

    private async Task ConferirAsync(CenarioDoEncerramentoDoPrazo[] cenarios, Guid? processoIlegivel)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        foreach (CenarioDoEncerramentoDoPrazo cenario in cenarios)
        {
            Guid processo = await db.Inscricoes.Where(i => i.Id == cenario.InscricaoId).Select(i => i.ProcessoSeletivoId).SingleAsync();
            DateTimeOffset? esperado = processo == processoIlegivel ? null : CenarioDoEncerramentoDoPrazo.Fim;
            List<DateTimeOffset?> prazos = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == cenario.InscricaoId)
                .Select(p => p.PrazoEncerradoNoFim).ToListAsync();
            prazos.Should().NotBeEmpty().And.OnlyContain(fim => fim == esperado);
        }
    }

    private async Task ConferirRepeticaoAsync(CenarioDoEncerramentoDoPrazo[] cenarios, MetricasDasFalhasDeLeituraDosPrazos metricas)
    {
        int[] antes = await RevisoesAsync(cenarios);
        await ExecutarAsync(cenarios, metricas);
        (await RevisoesAsync(cenarios)).Should().Equal(antes);
    }

    private async Task<int[]> RevisoesAsync(CenarioDoEncerramentoDoPrazo[] cenarios)
    {
        Guid[] ids = [.. cenarios.Select(c => c.InscricaoId)];
        await using UniPlusDbContext db = fixture.CreateDbContext();
        return await db.Inscricoes.Where(i => ids.Contains(i.Id)).OrderBy(i => i.Id).Select(i => i.Revisao).ToArrayAsync();
    }

    private sealed class MedicaoDaFalha : IDisposable
    {
        private readonly MeterListener _leitor = new();
        public MetricasDasFalhasDeLeituraDosPrazos Metricas { get; } = new();
        public List<string?> Processos { get; } = [];

        public MedicaoDaFalha()
        {
            _leitor.InstrumentPublished = (instrumento, leitor) =>
            {
                if (instrumento.Meter == Metricas.Medidor)
                    leitor.EnableMeasurementEvents(instrumento);
            };
            _leitor.SetMeasurementEventCallback<long>((_, _, marcas, _) => Processos.Add(marcas[0].Value?.ToString()));
            _leitor.Start();
        }

        public void Dispose()
        {
            _leitor.Dispose();
            Metricas.Dispose();
        }
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class LeituraDeInscricoesPedidasTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "Quem pede uma inscrição não lê as outras do processo")]
    public async Task LerAsync_UmaInscricaoPedida_NaoLeAsOutrasDoProcesso()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        Guid[] inscricoes = await apoio.AcrescentarInscricoesAsync(inscricao);
        await ReceberNotasAsync(escopo, apoio, inscricoes);
        ContadorDeLinhas contador = new();
        await using MonolitoDbContext contexto = CriarContexto(contador);
        LeitorDaEvidenciaDoRetornoDoInep leitor = new(contexto, new LeitorDasEdicoesDoEnem(contexto));
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await LerAsync(leitor, escopo, [inscricao]);
        resultado.Should().ContainSingle().Which.Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.ComResultado(2025));
        contador.Linhas.Should().BeLessThan(50);
        contador.Reiniciar();
        await LerAsync(leitor, escopo, null);
        contador.Linhas.Should().BeGreaterThan(1000);
    }

    private async Task ReceberNotasAsync(Escopo escopo, ApoioDaEvidenciaDoInepDeTeste apoio, Guid[] inscricoes)
    {
        DateTimeOffset fim = ApoioDaEvidenciaDoInepDeTeste.Encerramento;
        GeracaoDeEnvioAoInep envio = await apoio.EnviarAsync(fim.AddDays(1), inscricoes);
        InscritoComNota[] notas = [.. inscricoes.Select((id, indice) => new InscritoComNota(id, $"{indice + 1:D12}", Areas()))];
        LoteDeNotasDoEnem importacao = NovoLote(escopo, new(notas, [], []), Hash, fim.AddDays(2));
        await SalvarAsync(fixture, importacao);
        await apoio.ReceberAsync(envio, 1, importacao);
        await apoio.ReceberAsync(envio, 2, importacao);
    }

    private MonolitoDbContext CriarContexto(ContadorDeLinhas contador)
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>(
                UniPlusDbContextOptionsExtensions.BuildDesignTimeOptions<MonolitoDbContext>(UniPlusDbContext.EsquemaDaPlataforma))
            .UseNpgsql(fixture.ConnectionString)
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System), new AuditableInterceptor(TimeProvider.System), contador)
            .Options;
        return new MonolitoDbContext(options);
    }

    private static Task<IReadOnlyList<EvidenciasDaInscricaoDoInep>> LerAsync(
        LeitorDaEvidenciaDoRetornoDoInep leitor, Escopo escopo, Guid[]? inscricoes) =>
        leitor.LerAsync(new(escopo.ProcessoId, escopo.EtapaId, ApoioDaEvidenciaDoInepDeTeste.Periodo,
            ApoioDaEvidenciaDoInepDeTeste.Encerramento.AddDays(3), [Edicao], inscricoes));

    private sealed class ContadorDeLinhas : DbCommandInterceptor
    {
        public int Linhas { get; private set; }

        public void Reiniciar() => Linhas = 0;

        public override InterceptionResult DataReaderDisposing(DbCommand command, DataReaderDisposingEventData eventData, InterceptionResult result)
        {
            Linhas += eventData.ReadCount;
            return result;
        }
    }
}

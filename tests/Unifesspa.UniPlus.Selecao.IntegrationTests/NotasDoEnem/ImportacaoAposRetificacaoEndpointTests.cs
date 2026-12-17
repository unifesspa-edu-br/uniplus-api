namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

[Collection(CascadingCollection.Name)]
public sealed class ImportacaoAposRetificacaoEndpointTests
{
    private readonly CascadingFixture _fixture;
    private readonly ApoioDaImportacaoDeNotasDeTeste _apoio;

    public ImportacaoAposRetificacaoEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
        _apoio = new ApoioDaImportacaoDeNotasDeTeste(fixture);
    }

    [Fact(DisplayName = "o mesmo arquivo após retificação devolve a importação original")]
    public async Task Importar_MesmoArquivoAposRetificacao_DevolveLoteOriginal()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = _fixture.Factory.CreateClient();
        byte[] arquivo = Bytes([Linha(Pessoas[0], 1)]);
        Guid versaoInicial = await VersaoAtualAsync(cenario.Processo.ProcessoId);
        Guid primeiro = await ImportarPrimeiroLoteAsync(client, cenario, arquivo);
        Guid versaoRetificada = await PublicarRetificacaoAsync(cenario);

        HttpResponseMessage repetido = await ImportarAsync(client, cenario, arquivo);

        await ConferirRepeticaoAsync(primeiro, repetido);
        versaoRetificada.Should().NotBe(versaoInicial);
        (await LoteAsync(primeiro)).VersaoConfiguracaoId.Should().Be(versaoInicial);
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(1);
    }

    [Fact]
    public async Task Importar_ArquivoAnteriorAposRetificacao_PreservaNotasERegistros()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = _fixture.Factory.CreateClient();
        byte[] primeiroArquivo = Arquivo(0);
        Guid primeiro = await ImportarPrimeiroLoteAsync(client, cenario, primeiroArquivo);
        await ImportarPrimeiroLoteAsync(client, cenario, Bytes([Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]));
        await PublicarRetificacaoAsync(cenario);
        (Guid[] Lotes, Guid[] Lancamentos, Guid[] Avaliacoes, IReadOnlyList<LancamentoVigente> Notas) antes = await RegistrosAsync(cenario);
        HttpResponseMessage repetido = await ImportarAsync(client, cenario, primeiroArquivo);
        await ConferirRepeticaoAsync(primeiro, repetido);
        (Guid[] Lotes, Guid[] Lancamentos, Guid[] Avaliacoes, IReadOnlyList<LancamentoVigente> Notas) depois = await RegistrosAsync(cenario);
        depois.Should().BeEquivalentTo(antes);
        depois.Notas.Should().HaveCount(5).And.OnlyContain(n => n.Nota == 700m);
    }

    private static async Task ConferirRepeticaoAsync(Guid primeiro, HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await IdDoLoteAsync(resposta)).Should().Be(primeiro);
    }

    private async Task<(Guid[] Lotes, Guid[] Lancamentos, Guid[] Avaliacoes, IReadOnlyList<LancamentoVigente> Notas)> RegistrosAsync(Cenario cenario)
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid etapa = cenario.Processo.EtapaDoEnemId;
        Guid[] lotes = await db.LotesDeNotasDoEnem.Where(l => l.EtapaProcessoId == etapa).Select(l => l.Id).ToArrayAsync();
        Guid[] lancamentos = await db.LancamentosDeNota.Where(l => l.EtapaProcessoId == etapa).Select(l => l.Id).ToArrayAsync();
        Guid[] avaliacoes = await db.AvaliacoesDaEtapa.Where(a => a.EtapaProcessoId == etapa).Select(a => a.Id).ToArrayAsync();
        IReadOnlyList<LancamentoVigente> notas = await scope.ServiceProvider.GetRequiredService<ILancamentosDeNotaReader>()
            .ListarVigentesAsync(etapa, [.. cenario.Inscricoes.Values]);
        return (lotes, lancamentos, avaliacoes, notas);
    }

    private static async Task<Guid> ImportarPrimeiroLoteAsync(HttpClient client, Cenario cenario, byte[] arquivo)
    {
        HttpResponseMessage primeira = await ImportarAsync(client, cenario, arquivo);
        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        return await IdDoLoteAsync(primeira);
    }

    private async Task<Guid> VersaoAtualAsync(Guid processoId)
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId)
            .OrderByDescending(v => v.NumeroVersao).Select(v => v.Id).FirstAsync();
    }

    private async Task<Guid> PublicarRetificacaoAsync(Cenario cenario)
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid processoId = cenario.Processo.ProcessoId;
        ProcessoSeletivo processo = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterComConfiguracaoAsync(processoId))!;
        CertameDivulgado certame = (await new CertameDivulgadoRepository(db).ObterParaMutacaoAsync(processoId, CancellationToken.None))!;
        DadosEdital dados = DadosEdital.Criar(certame.Numero!, certame.InscricoesDe, certame.InscricoesAte, Guid.CreateVersion7()).Value!;
        await PublicacaoDoProcessoDeTeste.PublicarRetificacaoAsync(db, processoId, processo, dados);
        VersaoConfiguracao retificada = await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId)
            .OrderByDescending(v => v.NumeroVersao).FirstAsync();
        await AguardarVigenciaAsync(retificada.VigenteAPartirDe);
        return retificada.Id;
    }

    /// <summary>
    /// A importação lê a versão vigente no instante, e não a de maior número: a retificação gravada vigora um segundo depois da
    /// versão que ela sucede, então o teste espera esse instante passar antes de importar de novo.
    /// </summary>
    private static async Task AguardarVigenciaAsync(DateTimeOffset vigenteAPartirDe)
    {
        TimeSpan falta = vigenteAPartirDe - DateTimeOffset.UtcNow;
        if (falta > TimeSpan.Zero)
        {
            await Task.Delay(falta + TimeSpan.FromMilliseconds(50));
        }
    }

    private async Task<LoteDeNotasDoEnem> LoteAsync(Guid id)
    {
        await using AsyncServiceScope leitura = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = leitura.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        return await contexto.LotesDeNotasDoEnem.AsNoTracking().SingleAsync(l => l.Id == id);
    }

}

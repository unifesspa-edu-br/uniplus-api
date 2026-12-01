namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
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

    [Fact(DisplayName = "o mesmo arquivo após retificação cria lote na nova versão e a repetição devolve esse lote")]
    public async Task Importar_MesmoArquivoAposRetificacao_CriaLoteNovo()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = _fixture.Factory.CreateClient();
        byte[] arquivo = Bytes([Linha(Pessoas[0], 1)]);
        Guid versaoInicial = await VersaoAtualAsync(cenario.Processo.ProcessoId);
        Guid primeiro = await ImportarPrimeiroLoteAsync(client, cenario, arquivo);
        (await LoteAsync(primeiro)).VersaoConfiguracaoId.Should().Be(versaoInicial);
        Guid versaoRetificada = await PublicarRetificacaoAsync(cenario);

        HttpResponseMessage criado = await ImportarAsync(client, cenario, arquivo);
        HttpResponseMessage repetido = await ImportarAsync(client, cenario, arquivo);

        await ConferirLotesAposRetificacaoAsync(client, cenario, primeiro, versaoInicial, versaoRetificada, criado, repetido);
    }

    private static async Task<Guid> ImportarPrimeiroLoteAsync(HttpClient client, Cenario cenario, byte[] arquivo)
    {
        HttpResponseMessage primeira = await ImportarAsync(client, cenario, arquivo);
        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        return await IdDoLoteAsync(primeira);
    }

    private async Task ConferirLotesAposRetificacaoAsync(
        HttpClient client, Cenario cenario, Guid primeiro, Guid versaoInicial, Guid versaoRetificada,
        HttpResponseMessage criado, HttpResponseMessage repetido)
    {
        criado.StatusCode.Should().Be(HttpStatusCode.Created, await criado.Content.ReadAsStringAsync());
        Guid novo = await IdDoLoteAsync(criado);
        novo.Should().NotBe(primeiro);
        versaoRetificada.Should().NotBe(versaoInicial);
        repetido.StatusCode.Should().Be(HttpStatusCode.OK);
        (await IdDoLoteAsync(repetido)).Should().Be(novo);
        (await LoteAsync(novo)).VersaoConfiguracaoId.Should().Be(versaoRetificada);
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(2);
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
        return await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId)
            .OrderByDescending(v => v.NumeroVersao).Select(v => v.Id).FirstAsync();
    }

    private async Task<LoteDeNotasDoEnem> LoteAsync(Guid id)
    {
        await using AsyncServiceScope leitura = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = leitura.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        return await contexto.LotesDeNotasDoEnem.AsNoTracking().SingleAsync(l => l.Id == id);
    }

}

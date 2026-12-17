namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetornoPorParteAposProrrogacaoEndpointTests(CascadingFixture fixture)
{
    private readonly ApoioDaImportacaoDeNotasDeTeste _apoio = new(fixture);

    [Fact]
    public async Task Importar_AposProrrogacaoSemNovoEnvio_AceitaRetornoDoEnvioAnterior()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        await cenario.EnvioAsync();
        await ProrrogarAsync(cenario);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await ImportarAsync(client, cenario, Arquivo(0));
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Importar_AposProrrogacaoComNovoEnvio_RecusaRetornoDoEnvioAnterior()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        await cenario.EnvioAsync();
        await ProrrogarAsync(cenario);
        await cenario.GerarOutroEnvioAsync();
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await ImportarAsync(client, cenario, Arquivo(0));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.notas_do_enem.retorno_de_envio_superado");
    }

    private async Task ProrrogarAsync(Cenario cenario)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid processoId = cenario.Processo.ProcessoId;
        ProcessoSeletivo processo = (await ProcessoSeletivoRepositoryDeTeste.Criar(banco).ObterComConfiguracaoAsync(processoId))!;
        PeriodosRetificados.Periodo[] periodos = processo.CronogramaFases.Select((fase, indice) => new PeriodosRetificados.Periodo(
            fase.Chave.Valor, indice, fase.Inicio, fase.ColetaInscricao ? fase.Fim!.Value.AddDays(1) : fase.Fim)).ToArray();
        Result resultado = processo.AplicarDocumentoDaRetificacao(new(new(periodos, []), processo.Declaracao().Exigencias));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        CertameDivulgado certame = (await new CertameDivulgadoRepository(banco).ObterParaMutacaoAsync(processoId, CancellationToken.None))!;
        DadosEdital dados = DadosEdital.Criar(certame.Numero, certame.InscricoesDe, certame.InscricoesAte.AddDays(1), Guid.CreateVersion7()).Value!;
        await PublicacaoDoProcessoDeTeste.PublicarRetificacaoAsync(banco, processoId, processo, dados);
        await AguardarVigenciaDaVersaoMaisNovaAsync(banco, processoId);
    }

    private static async Task AguardarVigenciaDaVersaoMaisNovaAsync(UniPlusDbContext banco, Guid processoId)
    {
        DateTimeOffset vigenteAPartirDe = await banco.VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId).OrderByDescending(v => v.NumeroVersao)
            .Select(v => v.VigenteAPartirDe).FirstAsync();
        await AguardarVigenciaAsync(vigenteAPartirDe);
    }
}

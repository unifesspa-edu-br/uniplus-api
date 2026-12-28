namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDasDecisoesPorAplicar;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ReenvioComDocumentoAssinadoEndpointTests(CascadingFixture fixture, MinioContainerFixture minio)
    : IClassFixture<MinioContainerFixture>, IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);
    private readonly ArmazenamentoVerificadoDeTeste _armazenamento = new(minio, "reenvio-documento-assinado");
    private WebApplicationFactory<HostAssemblyMarker>? _host;
    private WebApplicationFactory<HostAssemblyMarker> Host => _host ?? throw new InvalidOperationException("Servidor não iniciado.");

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);
        await _armazenamento.PrepararAsync();
        await _armazenamento.GravarVerificadoAsync("preparo", [1], "application/pdf");
        _host = DocumentoPelaRotaDeTeste.CriarHost(fixture).WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(_armazenamento.Verificados))));
    }

    public async Task DisposeAsync() => await Host.DisposeAsync();

    [Fact(DisplayName = "O reenvio da decisão sobre nota impede publicar o definitivo com o documento assinado do cálculo anterior")]
    public async Task Reenviar_DecisaoFavoravelDepoisDoDocumentoAssinado_RecusaPublicacaoDoCalculoDesatualizado()
    {
        Cenario processo = await _apoio.PrepararComNotasAsync();
        CenarioDoAssinadoPelaRota documento = await PrepararDocumentoAsync(processo);
        CenarioDoAssinadoPelaRota.ArquivoAssinado[] assinados = await documento.ReceberTodosAsync(await documento.PartesAsync(), _armazenamento);
        assinados.Should().NotBeEmpty();
        Guid principal = await documento.PrincipalAsync();
        (await ImpedimentosDoDefinitivoAsync(Host, processo)).Should().BeEmpty();
        DecisaoDeRecursoSobreNotaEvent decisao = await CriarDecisaoAsync(fixture, Host, processo, SentidoDoMotivo.Favoravel);
        ConferirResultado(await ReenviarAsync(Host, processo, decisao.DecisaoId, Guid.NewGuid().ToString()), "APLICADA");
        await ConferirNotaAsync(decisao.DecisaoId);
        (await ImpedimentosDoDefinitivoAsync(Host, processo)).Should().Contain(CalculoDefasado);
        JsonElement recusa = await CorpoAsync(await documento.PublicarListaAsync(principal, assinados), HttpStatusCode.UnprocessableEntity);
        recusa.GetRawText().Should().Contain(CalculoDefasado);
        await ConferirAusenciaDoAtoAsync(processo);
    }

    private async Task<CenarioDoAssinadoPelaRota> PrepararDocumentoAsync(Cenario processo)
    {
        await DocumentoPelaRotaDeTeste.ConcederAsync(fixture, Marlene, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        await PublicarPreliminarAsync(fixture, Host, processo, comPareceres: true);
        JsonElement calculo = await CorpoAsync(await PedirAsync(Host, processo, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(
            fixture, Host, processo, calculo.GetProperty("id").GetGuid(), HostComCalculoDeTeste.Definitivo.Id);
        CenarioDoAssinadoPelaRota documento = new(fixture, Host, rotas, _armazenamento.Verificados);
        await documento.PrepararAsync(DateTimeOffset.UtcNow, "Espera");
        return documento;
    }

    private async Task ConferirNotaAsync(Guid decisaoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        AvaliacaoDaEtapa nota = await banco.Set<AvaliacaoDaEtapa>().SingleAsync(avaliacao => avaliacao.DecisaoId == decisaoId);
        nota.Nota.Should().Be(900m);
    }

    private async Task ConferirAusenciaDoAtoAsync(Cenario processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string item = IdentidadeDoItemDoEdital.DaFase(FaseDoResultadoDeTeste.Fase, HostComCalculoDeTeste.Definitivo).Chave;
        Guid processoId = processo.Processo.ProcessoId;
        (await banco.Set<AtoDoProcesso>().CountAsync(ato => ato.ProcessoSeletivoId == processoId && ato.ItemDoEdital == item)).Should().Be(0);
    }
}

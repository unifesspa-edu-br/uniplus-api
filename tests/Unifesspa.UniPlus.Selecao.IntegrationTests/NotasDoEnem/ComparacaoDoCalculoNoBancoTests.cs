namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.CalculoPelaRotaDeTeste;

/// <summary>A comparação do cálculo gravado pela rota com as inscrições e as notas que estão no banco.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class ComparacaoDoCalculoNoBancoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Marta = "marta.comparacao";
    private readonly WebApplicationFactory<HostAssemblyMarker> _host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marta);

    public async Task DisposeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marta);
        await _host.DisposeAsync();
    }

    [Fact(DisplayName = "O cálculo está atualizado até um dado lido mudar, e volta a estar quando o dado volta a ser o mesmo")]
    public async Task CompararAsync_DadoMudaEVolta()
    {
        Cenario cenario = await PrepararComNotasAsync(fixture, Marta);
        await CorpoAsync(await PedirAsync(_host, cenario, Marta), HttpStatusCode.Created);

        CalculoComparado logoDepois = await CompararAsync(cenario);
        string numero = await RenumerarAsync(fixture, cenario.Inscricoes[0], "UNI-99999995");
        CalculoComparado comOutroNumero = await CompararAsync(cenario);
        await RenumerarAsync(fixture, cenario.Inscricoes[0], numero);
        CalculoComparado comOMesmoNumero = await CompararAsync(cenario);

        ConferirSemCausas(logoDepois, motivo: null);
        ConferirSemCausas(comOutroNumero, MotivoDaDesatualizacaoDoCalculo.DadosAlterados);
        ConferirSemCausas(comOMesmoNumero, motivo: null);
    }

    private static void ConferirSemCausas(CalculoComparado comparado, MotivoDaDesatualizacaoDoCalculo? motivo)
    {
        comparado.Motivo.Should().Be(motivo);
        comparado.Causas.Should().BeEmpty();
    }

    private async Task<CalculoComparado> CompararAsync(Cenario cenario)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        Guid processo = cenario.Processo.ProcessoId;
        Guid item = HostComCalculoDeTeste.Resultado.Id;
        ConfiguracaoVigente vigente = (await servicos.GetRequiredService<ConfiguracaoVigenteDoProcesso>().LerAsync(processo, DateTimeOffset.UtcNow, default)).Value!;
        OcorrenciaDoItemDoEdital ocorrencia = (await servicos.GetRequiredService<LeituraDaOcorrenciaDoItem>().LerAsync(processo, item, vigente, default)).Value!;
        UltimoCalculoDaClassificacao? ultimo = await servicos.GetRequiredService<ILeitorDoUltimoCalculoDaClassificacao>().LerAsync(ocorrencia);
        return (await servicos.GetRequiredService<ComparacaoDoCalculoComOsDadosAtuais>()
            .CompararAsync(processo, item, vigente, ultimo!, DateTimeOffset.UtcNow, default)).Value!;
    }
}

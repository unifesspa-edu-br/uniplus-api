namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>A comparação do cálculo gravado pela rota com as inscrições e as notas que estão no banco.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class ComparacaoDoCalculoNoBancoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);
    private readonly WebApplicationFactory<HostAssemblyMarker> _host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, ApoioDoCalculoPelaRota.Marlene);

    public async Task DisposeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, ApoioDoCalculoPelaRota.Marlene);
        await _host.DisposeAsync();
    }

    [Fact(DisplayName = "O cálculo fica desatualizado quando o número de uma inscrição muda, e volta a estar atualizado quando o número volta")]
    public async Task CompararAsync_NumeroMudaEVolta()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        string numero = string.Empty;

        await ConferirQueMudaEVoltaAsync(cenario,
            mudar: async () => numero = await _apoio.RenumerarAsync(cenario.Inscricoes[0], "UNI-99999995"),
            voltar: () => _apoio.RenumerarAsync(cenario.Inscricoes[0], numero));
    }

    [Fact(DisplayName = "O cálculo fica desatualizado quando se importa outra nota, e volta a estar atualizado quando se importa de novo a anterior")]
    public async Task CompararAsync_NotaMudaEVolta()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        string primeiraPessoa = ArquivoDoInepSintetico.Linha(Pessoas[0], 1);

        // Ao voltar, as linhas trocam de ordem: o mesmo arquivo não seria importado outra vez.
        await ConferirQueMudaEVoltaAsync(cenario,
            mudar: () => ImportarEConfirmarAsync(cenario, primeiraPessoa, LinhaDaSegundaPessoa(notaDeRedacao: "940")),
            voltar: () => ImportarEConfirmarAsync(cenario, LinhaDaSegundaPessoa(), primeiraPessoa));
    }

    [Fact(DisplayName = "O cálculo fica desatualizado quando a banca escolhe outra linha do conflito, e volta a estar atualizado quando ela volta à anterior")]
    public async Task CompararAsync_DecisaoDoConflitoMudaEVolta()
    {
        Cenario cenario = await _apoio.PrepararAsync();
        await _apoio.ImportarLinhasAsync(cenario, ArquivoDoInepSintetico.Linha(Pessoas[0], 1), LinhaDaSegundaPessoa(), LinhaDaSegundaPessoa(notaDeRedacao: "940"));
        await EscolherLinhaAsync(cenario, 2);

        await ConferirQueMudaEVoltaAsync(cenario, mudar: () => EscolherLinhaAsync(cenario, 3), voltar: () => EscolherLinhaAsync(cenario, 2));
    }

    [Fact(DisplayName = "O cálculo fica desatualizado quando uma inscrição é cancelada, e volta a estar atualizado se ela volta a ser enviada")]
    public async Task CompararAsync_SituacaoMudaEVolta()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();

        await ConferirQueMudaEVoltaAsync(cenario,
            mudar: () => MudarSituacaoAsync(cenario.Inscricoes[1], SituacaoInscricao.Cancelada),
            voltar: () => MudarSituacaoAsync(cenario.Inscricoes[1], SituacaoInscricao.Enviada));
    }

    private async Task ConferirQueMudaEVoltaAsync(Cenario cenario, Func<Task> mudar, Func<Task> voltar)
    {
        await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);
        ConferirSemCausas(await CompararAsync(cenario), motivo: null);

        await mudar();
        ConferirSemCausas(await CompararAsync(cenario), MotivoDaDesatualizacaoDoCalculo.DadosAlterados);

        await voltar();
        ConferirSemCausas(await CompararAsync(cenario), motivo: null);
    }

    // O arquivo ou a decisão que chega depois da confirmação a invalida, e o cálculo ficaria com pendência.
    private async Task ImportarEConfirmarAsync(Cenario cenario, params string[] linhas)
    {
        await _apoio.ImportarLinhasAsync(cenario, linhas);
        await _apoio.ConfirmarNoBancoAsync(cenario);
    }

    private async Task EscolherLinhaAsync(Cenario cenario, int linha)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        Guid ocorrencia = await ApoioDoConflito.OcorrenciaAsync(cliente, cenario);
        using HttpResponseMessage resposta = await ApoioDoConflito.DecidirAsync(
            cliente, cenario, ocorrencia, cenario.Processo.OfertaTecnologicaId, "A nota escolhida corresponde ao documento apresentado.", linha);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        await _apoio.ConfirmarNoBancoAsync(cenario);
    }

    private Task<int> MudarSituacaoAsync(Guid inscricao, SituacaoInscricao situacao) => _apoio.NoBancoAsync(db =>
        db.Inscricoes.Where(i => i.Id == inscricao).ExecuteUpdateAsync(s => s.SetProperty(static i => i.Situacao, situacao)));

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

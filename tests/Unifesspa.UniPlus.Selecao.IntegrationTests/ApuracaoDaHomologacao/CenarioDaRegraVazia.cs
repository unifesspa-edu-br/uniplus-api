namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

internal static class CenarioDaRegraVazia
{
    public static async Task<CenarioDaConsultaComPostgres> CriarAsync(CascadingFixture fixture)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(
            banco, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Processo {Guid.NewGuid():N}" });
        await PublicarAsync(fixture, processo.Id, documento.Id);
        VersaoConfiguracao versao = await banco.VersoesConfiguracao.AsNoTracking().SingleAsync(v => v.ProcessoSeletivoId == processo.Id);
        await AtoNoRegistroCentral.LerAsync(fixture.Factory, versao.AtoCriadorId);
        await AguardarDivulgacaoAsync(fixture, processo.Id);
        AtoAutorizadoDaBanca ato = Ato(escopo.ServiceProvider, versao);
        return new(escopo, new(processo.Id, Guid.Empty, Guid.Empty, Guid.Empty), ato);
    }

    internal static async Task<AtoAutorizadoDaBanca> AtoAsync(IServiceProvider servicos, Guid processoId)
    {
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao versao = await banco.VersoesConfiguracao.AsNoTracking()
            .SingleAsync(item => item.ProcessoSeletivoId == processoId);
        return Ato(servicos, versao);
    }

    internal static AtoAutorizadoDaBanca Ato(IServiceProvider servicos, VersaoConfiguracao versao)
    {
        Result<EnvelopeReidratado> configuracaoReidratada = servicos.GetRequiredService<IRegistroCodecsEnvelope>().Reidratar(versao);
        configuracaoReidratada.IsSuccess.Should().BeTrue(configuracaoReidratada.Error?.Message);
        FaseCronograma fase = configuracaoReidratada.Value!.Configuracao.Cronograma.CronogramaFases.Single(f => f.RegraDeHomologacao is not null);
        Guid banca = fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.HomologacaoDasInscricoes).Id;
        return new(versao.Id, new UnidadeDaFase(fase.Id, fase.UnidadeResponsavel!.OrigemId), fase.TipoFaseOrigemId,
            VinculosDaBanca.From(fase.Id, banca).Value!);
    }

    internal static async Task PublicarAsync(CascadingFixture fixture, Guid processo, Guid documento)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        object ato = CriarAtoDePublicacao();
        using HttpRequestMessage pedido = ApoioDaImportacaoDeNotasDeTeste.Requisicao(HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processo}/publicacao", JsonContent.Create(new { numero = "001/2027", documentoEditalId = documento, ato }));
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("N"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static object CriarAtoDePublicacao() => new
    {
        orgao = "CEPS",
        serie = "EDITAL",
        ano = 2027,
        dataDoAto = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        assinante = "Diretor do CEPS",
        tipoAtoCodigo = DadosDoAtoDeTeste.TipoAbertura
    };

    internal static async Task AguardarDivulgacaoAsync(CascadingFixture fixture, Guid processo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        DateTimeOffset limite = DateTimeOffset.UtcNow.AddSeconds(30);
        do
        {
            using HttpResponseMessage resposta = await cliente.GetAsync($"/api/selecao/certames/{processo}");
            if (resposta.StatusCode == HttpStatusCode.OK) return;
            await Task.Delay(300);
        }
        while (DateTimeOffset.UtcNow < limite);
        throw new TimeoutException("A divulgação do processo não foi encontrada.");
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PrazoDoResultadoDaClassificacaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string CodigoDaFase = "CLASSIFICACAO_ESPECIAL";

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task PreliminarDaClassificacao_AbreEMostraPrazoNaFaseDeclarada()
    {
        await PrepararCalendarioAsync();
        ApoioDaImportacaoDeNotasDeTeste.Cenario cenario = await new ApoioDoCalculoPelaRota(fixture).PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, ajustar: ComRecurso);
        Guid ato = await PublicarPreliminarAsync(fixture, host, cenario);
        PrazoGravado prazo = (await PrazosDeRecursoNoBanco.DoProcessoAsync(host.Services, cenario.Processo.ProcessoId)).Should().ContainSingle().Subject;
        prazo.AtoId.Should().Be(ato);
        await ConferirConsultaAsync(host, cenario.Processo.ProcessoId, prazo);
    }

    private async Task PrepararCalendarioAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await ProcessoSeletivoPublicavelSeeder.GarantirCalendarioVigenteDoRecursoAsync(banco, new() { Nome = "Processo de teste", ComCicloDeRecurso = true });
    }

    private static ConfiguracaoPublicada ComRecurso(ConfiguracaoPublicada configuracao)
    {
        RegraRecursoFase recurso = HomologacaoDasInscricoesDeTeste.RegraDeRecurso(FaseDoResultadoDeTeste.Resultado.Id);
        FaseCronograma fase = FaseDoResultadoDeTeste.ComRecurso(FaseDoResultadoDeTeste.Fase, "classificacao_especial", CodigoDaFase, recurso);
        CronogramaDeclarado anterior = configuracao.Cronograma;
        ReferenciaRegra contagem = ReferenciaRegra.De(ConvencaoDeContagemDoPrazo.ExcluiDiaInicial.Codigo(), "v1", new string('a', 64));
        CronogramaDeclarado cronograma = new(anterior.Localidade, contagem, [.. anterior.CronogramaFases.Where(f => f.Id != fase.Id), fase], anterior.ConferenciasDasBancas);
        return new(cronograma, configuracao.Avaliacao, configuracao.Vagas, configuracao.Exigencias, configuracao.Coleta,
            configuracao.DivulgacaoETaxa, configuracao.IdentificadorLegivel)
        {
            DatasDeReferenciaDosDados = configuracao.DatasDeReferenciaDosDados,
            Nome = configuracao.Nome,
        };
    }

    private static async Task ConferirConsultaAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid processoId, PrazoGravado gravado)
    {
        using HttpClient cliente = host.CreateClient();
        JsonElement fases = (await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(cliente, processoId)).GetProperty("fases");
        JsonElement fase = fases.EnumerateArray().Single(f => f.GetProperty("codigo").GetString() == CodigoDaFase);
        JsonElement produto = fase.GetProperty("produtos").EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == FaseDoResultadoDeTeste.Resultado.Id);
        JsonElement prazo = produto.GetProperty("prazoDeRecurso");
        prazo.GetProperty("inicioDaAdmissao").GetDateTimeOffset().Should().Be(gravado.InicioDaAdmissao);
        prazo.GetProperty("inicioDaContagem").GetDateTimeOffset().Should().Be(gravado.InicioDaContagem);
        prazo.GetProperty("encerraEm").GetDateTimeOffset().Should().Be(gravado.FimExclusivo);
    }
}

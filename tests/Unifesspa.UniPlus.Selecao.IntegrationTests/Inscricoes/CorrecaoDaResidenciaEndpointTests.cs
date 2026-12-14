namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class CorrecaoDaResidenciaEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Get_CorrecaoDeArquivo_PreservaResidenciaEAvaliacao()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = ProcessoComModalidadeDoPara();
        await PublicarAsync(processo);
        JsonElement inicio = await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        await EnviarAsync(cliente, processo, inicio);
        JsonElement enviada = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        ConferirEnviada(enviada);
        await CriarCorrecaoDeArquivoAsync(host, processo.Id);
        JsonElement corrigida = await InscricaoPelaBordaDeTeste.LerAsync(cliente, processo.Id);
        ConferirEnviada(corrigida);
    }

    private static void ConferirEnviada(JsonElement enviada)
    {
        enviada.GetProperty("formulario").GetProperty("derivados").GetProperty("UF_RESIDENCIA").GetString().Should().Be("PA");
        enviada.GetProperty("avaliacao").GetProperty("modalidades").GetProperty("itens").GetArrayLength().Should().Be(1);
    }

    private static ProcessoSeletivo ProcessoComModalidadeDoPara()
    {
        CondicaoDnf condicao = CondicaoDnf.Criar("UF_RESIDENCIA", Operador.Igual, JsonSerializer.SerializeToElement("PA")).Value!;
        PredicadoDnf regra = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        ModalidadeSelecionada ampla = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla,
            ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with
        { RegraRemanejamento = null, RegraDeAplicabilidade = regra }, 40).Value!;
        return NovoProcessoDeInscricao(nameof(Get_CorrecaoDeArquivo_PreservaResidenciaEAvaliacao), modalidades: [ampla]);
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost() => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(CenarioDeInscricaoPublicada.DentroDoPeriodo));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(CenarioDeInscricaoPublicada.GeoQueConfirma()));
        }));

    private async Task PublicarAsync(ProcessoSeletivo processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo, relogio: CenarioDeInscricaoPublicada.DentroDoPeriodo);
    }

    private static async Task EnviarAsync(HttpClient cliente, ProcessoSeletivo processo, JsonElement inicio)
    {
        InscricaoRequest pedido = CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, new Dictionary<string, JsonElement>());
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao/envio", "recibo-da-inscricao", pedido, inicio.GetProperty("eTag").GetString(), null);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task CriarCorrecaoDeArquivoAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid processoId)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        IConsultasDaInscricaoDoDono consultas = escopo.ServiceProvider.GetRequiredService<IConsultasDaInscricaoDoDono>();
        DonoDaInscricao dono = (await consultas.ObterDonoDaAtivaPorProcessoECpfAsync(processoId, PersonasDeTeste.FernandaDrumond))!;
        Inscricao inscricao = (await consultas.ObterPorIdECpfEContaAsync(dono.InscricaoId, PersonasDeTeste.FernandaDrumond, dono.ContaId))!;
        ICorrecaoPendenteRepository repositorio = escopo.ServiceProvider.GetRequiredService<ICorrecaoPendenteRepository>();
        CorrecoesDaInscricao correcoes = await repositorio.ObterDaInscricaoAsync(inscricao.Id);
        string codigo = inscricao.Formulario.FormulariosDasRespostas.FormularioDoDado("ENDERECO_RESIDENCIAL")!;
        correcoes.MarcarRetirada(codigo, Guid.NewGuid(), inscricao.Formulario);
        await repositorio.GravarAsync(correcoes);
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
    }
}

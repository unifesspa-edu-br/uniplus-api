namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

[Collection(CascadingCollection.Name)]
public sealed class RegistroDasRecusasNasPortariasEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Listar_SemPermissaoEmNenhumaAnalise_RegistraAsRecusas()
    {
        await using CenarioDeDesignacaoParaAutorizacao processo = await CriarProcessoAsync();
        RegistroDeDecisoesDeTeste registros = new();
        await using PortariaNoHost host = ComRegistros(registros);
        string conta = await host.ContaNaUnidadeAsync(Guid.NewGuid());
        using HttpResponseMessage resposta = await host.EnviarAsync(HttpMethod.Get, processo.ProcessoId, "portarias", conta);

        await ConferirRespostaDeProcessoInexistenteAsync(host, HttpMethod.Get, conta, resposta);
        await ConferirRecusasAsync(registros, processo, conta, PermissaoSelecao.BancasConsultar);
    }

    [Fact]
    public async Task Cadastrar_SemPermissaoEmNenhumaAnalise_RegistraAsRecusasESemGravacao()
    {
        await using CenarioDeDesignacaoParaAutorizacao processo = await CriarProcessoAsync();
        RegistroDeDecisoesDeTeste registros = new();
        await using PortariaNoHost host = ComRegistros(registros);
        string conta = await host.ContaNaUnidadeAsync(Guid.NewGuid());
        int antes = await ContarPortariasAsync(processo);
        using HttpResponseMessage resposta = await host.EnviarAsync(HttpMethod.Post, processo.ProcessoId, "portarias", conta, await PedidoAsync(processo));

        await ConferirRespostaDeProcessoInexistenteAsync(host, HttpMethod.Post, conta, resposta, await PedidoAsync(processo));
        await ConferirRecusasAsync(registros, processo, conta, PermissaoSelecao.BancasDesignar);
        (await ContarPortariasAsync(processo)).Should().Be(antes);
    }

    [Fact]
    public async Task Listar_ComPermissaoEmUmaAnalise_NaoRegistraRecusaDaOutra()
    {
        await using CenarioDeDesignacaoParaAutorizacao processo = await CriarProcessoAsync();
        RegistroDeDecisoesDeTeste registros = new();
        await using PortariaNoHost host = ComRegistros(registros);
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        using HttpResponseMessage resposta = await host.EnviarAsync(HttpMethod.Get, processo.ProcessoId, "portarias", conta);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        RegistrosDaConta(registros, processo.ProcessoId, conta, PermissaoSelecao.BancasConsultar)
            .Should().NotContain(registro => !registro.Permitido);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task RegistroIndisponivel_RespondeSemDadosESemGravacao(string metodo)
    {
        await using CenarioDeDesignacaoParaAutorizacao processo = await CriarProcessoAsync();
        await using PortariaNoHost host = new(fixture, servicos => servicos.TrocarServicoDeTeste(
            ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, AcessoAFaseDoProcessoEndpointTests.RegistroQueFalha>()));
        string conta = await host.ContaNaUnidadeAsync(Guid.NewGuid());
        int antes = await ContarPortariasAsync(processo);
        using HttpResponseMessage resposta = await host.EnviarAsync(new HttpMethod(metodo), processo.ProcessoId, "portarias", conta, await PedidoAsync(processo));

        await ConferirIndisponibilidadeAsync(resposta);
        (await ContarPortariasAsync(processo)).Should().Be(antes);
    }

    private async Task<CenarioDeDesignacaoParaAutorizacao> CriarProcessoAsync()
    {
        CenarioDeDesignacaoParaAutorizacao processo = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        await ProcessoComUnidadeDasBancas.DeclararUnidadeDasBancasAsync(processo.Contexto, processo.ProcessoId, UnidadesDeTeste.Cga);
        return processo;
    }

    private PortariaNoHost ComRegistros(RegistroDeDecisoesDeTeste registros) => new(fixture, servicos =>
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito>(registros)));

    private static async Task<object> PedidoAsync(CenarioDeDesignacaoParaAutorizacao processo) => new
    {
        numero = "30/2026",
        data = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1),
        analises = new[] { processo.Banca.BancaId, (await processo.BancaDaEtapaAsync()).BancaId },
    };

    private static Task<int> ContarPortariasAsync(CenarioDeDesignacaoParaAutorizacao processo) => processo.Contexto
        .Set<PortariaDeDesignacao>().AsNoTracking().CountAsync(portaria => portaria.ProcessoSeletivoId == processo.ProcessoId);

    private static async Task ConferirRecusasAsync(RegistroDeDecisoesDeTeste registros, CenarioDeDesignacaoParaAutorizacao processo,
        string conta, PermissaoSelecao permissao)
    {
        RegistroDecisaoAcesso[] recusas = RegistrosDaConta(registros, processo.ProcessoId, conta, permissao);
        recusas.Should().OnlyContain(registro => !registro.Permitido
            && registro.ResourceTipo == ResourceTiposSelecao.BancaDaFase
            && registro.MotivoNegativa == ValoresCanonicos.De(MotivoNegativa.SemConcessaoAplicavel));
        recusas.Select(registro => (registro.ResourceId, registro.UnidadeProprietariaId)).Should().BeEquivalentTo(await AnalisesAsync(processo));
    }

    // Cada banca da fase é de uma análise, na unidade da fase; a da etapa é de outra, na unidade das bancas da etapa.
    private static async Task<(Guid?, Guid?)[]> AnalisesAsync(CenarioDeDesignacaoParaAutorizacao processo)
    {
        List<FaseCronograma> fases = await processo.Contexto.Set<FaseCronograma>().AsNoTracking()
            .Include(fase => fase.BancasRequeridas).Where(fase => fase.ProcessoSeletivoId == processo.ProcessoId).ToListAsync();
        return [.. fases.SelectMany(fase => fase.BancasRequeridas).Select(banca => ((Guid?)banca.Id, (Guid?)UnidadesDeTeste.Ceps.OrigemId)),
            ((await processo.BancaDaEtapaAsync()).BancaId, UnidadesDeTeste.Cga.OrigemId)];
    }

    private static RegistroDecisaoAcesso[] RegistrosDaConta(RegistroDeDecisoesDeTeste registros, Guid processo, string conta, PermissaoSelecao permissao) =>
        [.. registros.Registrados.Where(registro => registro.ProcessoId == processo && registro.AtorContaId == conta
            && registro.Permissao == permissao.Codigo)];

    private static async Task ConferirRespostaDeProcessoInexistenteAsync(PortariaNoHost host, HttpMethod metodo, string conta,
        HttpResponseMessage resposta, object? corpo = null)
    {
        using HttpResponseMessage inexistente = await host.EnviarAsync(metodo, Guid.NewGuid(), "portarias", conta, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound).And.Be(inexistente.StatusCode);
        JsonNode.DeepEquals(await ProblemaAsync(resposta), await ProblemaAsync(inexistente)).Should().BeTrue();
    }

    private static async Task<JsonObject> ProblemaAsync(HttpResponseMessage resposta)
    {
        JsonObject problema = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject();
        problema.Remove("traceId");
        problema.Remove("instance");
        return problema;
    }

    private static async Task ConferirIndisponibilidadeAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        JsonObject problema = await ProblemaAsync(resposta);
        problema["code"]!.GetValue<string>().Should().Be("uniplus.autorizacao.registro_de_acesso.falha_ao_gravar");
        problema.ContainsKey("portarias").Should().BeFalse();
        problema.ContainsKey("id").Should().BeFalse();
        problema.ContainsKey("analises").Should().BeFalse();
    }
}

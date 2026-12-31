namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static AgendaPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class AcessoAClassificacaoEResultadosEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    [Theory]
    [InlineData(false, false, PermissaoSelecao.ClassificacaoConsultar)]
    [InlineData(true, false, PermissaoSelecao.ClassificacaoCalcular)]
    [InlineData(false, true, PermissaoSelecao.DocumentosDaFasePublicar)]
    public async Task Rotas_QuemSoAgendaEConsultaDadosSensiveis_Recusam(bool gravar, bool resultados, PermissaoSelecao permissao)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.DadosSensiveisConsultar);
        using HttpResponseMessage acessoAgenda = await agenda.ObterAsync(Resumo);
        acessoAgenda.StatusCode.Should().Be(HttpStatusCode.OK);
        string rota = await RotaAsync(agenda, resultados);
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage recusada = await EnviarAsync(agenda, rota, gravar, chave);
        recusada.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await agenda.ConcederAsync(permissao);
        using HttpResponseMessage permitida = await EnviarAsync(agenda, rota, gravar, chave);
        permitida.StatusCode.Should().NotBe(HttpStatusCode.NotFound, await permitida.Content.ReadAsStringAsync());
        permitida.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
    }

    private static async Task<string> RotaAsync(AgendaPelaRotaDeTeste agenda, bool resultados)
    {
        string processo = $"/api/selecao/processos-seletivos/{agenda.Cenario.ProcessoId}";
        if (resultados) return $"{processo}/resultados-preliminares";
        FaseCronograma fase = await agenda.Cenario.Contexto.Set<FaseCronograma>().Include(item => item.Produtos)
            .SingleAsync(item => item.ProcessoSeletivoId == agenda.Cenario.ProcessoId);
        return $"{processo}/produtos-previstos/{fase.Produtos.First().Id}/calculos-da-classificacao";
    }

    private static Task<HttpResponseMessage> EnviarAsync(AgendaPelaRotaDeTeste agenda, string rota, bool gravar, string chave) =>
        agenda.EnviarAsync(gravar ? HttpMethod.Post : HttpMethod.Get, rota,
            completar: pedido => pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave));
}

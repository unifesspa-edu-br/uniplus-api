namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class AcessoDaConsultaDeTeste
{
    public static async Task<string> ConcederAsync(CascadingFixture fixture, Guid processo, bool parecer = true, bool designar = true)
    {
        string pessoa = $"consulta.apuracao.{Guid.NewGuid():N}";
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services,
            [parecer ? PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Codigo : PermissaoSelecao.DadosInternosConsultar.Codigo]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, pessoa, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        if (designar)
        {
            await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
            AtoAutorizadoDaBanca ato = await CenarioDaRegraVazia.AtoAsync(escopo.ServiceProvider, processo);
            await ProcessoDoEnemPublicadoDeTeste.DesignarAsync(fixture, (processo, ato),
                new PessoaDaBanca(TestAuthHandler.DefaultIssuer, pessoa), FuncaoNaBanca.Integrante);
        }
        return pessoa;
    }

    public static HttpRequestMessage Pedido(string rota, string pessoa)
    {
        HttpRequestMessage pedido = ApoioDaImportacaoDeNotasDeTeste.Requisicao(HttpMethod.Get, rota);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, pessoa);
        return pedido;
    }
}

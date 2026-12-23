namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RecusaLida;

/// <summary>
/// O resultado preliminar que a retificação mandou publicar de novo, pelos endpoints no host real: a consulta mostra o item aberto
/// no ciclo 2, a publicação é aceita e grava o ciclo e a publicação que substitui, a segunda publicação do mesmo ciclo é recusada,
/// o definitivo espera o novo preliminar e o fim do prazo de recurso dele, e a consulta e o envio respondem o mesmo sobre o que se pode publicar.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class CicloNovoDoResultadoPreliminarEndpointTests
{
    private const string Diogo = "diogo.souza";
    private const string ProdutoJaPublicado = "uniplus.selecao.ato_do_processo.produto_ja_publicado";
    private const string PreliminarNaoPublicado = "uniplus.selecao.ato_do_processo.preliminar_nao_publicado";

    private readonly CascadingFixture _fixture;

    public CicloNovoDoResultadoPreliminarEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "Depois da retificação que declara o ciclo novo, a consulta mostra o preliminar aberto no ciclo 2, sem ato, com o preliminar do ciclo 1 entre as publicações anteriores")]
    public async Task ConsultaDepoisDaRetificacao_MostraOPreliminarAbertoNoCicloDois()
    {
        ProcessoComCicloNovoAberto cenario = await CriarAsync(nameof(ConsultaDepoisDaRetificacao_MostraOPreliminarAbertoNoCicloDois));

        ItemPrevistoLido preliminar = await cenario.ItemAsync(cenario.PreliminarDaFase);

        preliminar.Should().BeEquivalentTo(new ItemPrevistoLido("ABERTO", 2, null, [cenario.PublicacaoDoCicloUm], true, null, null));
    }

    [Fact(DisplayName = "Publicar o novo preliminar é aceito e grava o ciclo 2 e a publicação do ciclo 1 que ele substitui; o preliminar anterior segue publicado e consultável")]
    public async Task PublicacaoDoNovoPreliminar_GravaOCicloELigaAAnterior()
    {
        ProcessoComCicloNovoAberto cenario = await CriarAsync(nameof(PublicacaoDoNovoPreliminar_GravaOCicloELigaAAnterior));

        Guid novo = await cenario.Processo.PublicarOItemAsync(cenario.PreliminarDaFase);

        IReadOnlyList<AtoLido> atos = await cenario.AtosAsync();
        atos.Should().ContainEquivalentOf(new AtoLido(novo, 2, cenario.PublicacaoDoCicloUm));
        atos.Should().ContainEquivalentOf(new AtoLido(cenario.PublicacaoDoCicloUm, 1, null), "o preliminar do ciclo 1 não é apagado nem trocado");
        (await cenario.ItemAsync(cenario.PreliminarDaFase)).Should()
            .BeEquivalentTo(new ItemPrevistoLido("PUBLICADO", 2, novo, [cenario.PublicacaoDoCicloUm], false, "JA_PUBLICADO", null), static opcoes => opcoes.Excluding(static item => item.MensagemDoImpedimento));
    }

    [Fact(DisplayName = "A segunda publicação do preliminar no mesmo ciclo é recusada como já publicado, e só um ato original do ciclo 2 fica gravado")]
    public async Task SegundaPublicacaoNoMesmoCiclo_ERecusadaComoJaPublicada()
    {
        ProcessoComCicloNovoAberto cenario = await CriarAsync(nameof(SegundaPublicacaoNoMesmoCiclo_ERecusadaComoJaPublicada));
        await cenario.Processo.PublicarOItemAsync(cenario.PreliminarDaFase);
        int atosAntes = (await cenario.AtosAsync()).Count;

        using HttpResponseMessage resposta = await cenario.PublicarAsync(cenario.PreliminarDaFase);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, ProdutoJaPublicado);
        (await cenario.ContarOriginaisDoCicloAsync(cenario.PreliminarDaFase, 2)).Should().Be(1);
        (await cenario.AtosAsync()).Should().HaveCount(atosAntes);
    }

    [Fact(DisplayName = "O definitivo é recusado como preliminar não publicado, com a mensagem do novo preliminar exigido pela retificação, até o novo preliminar sair; depois é aceito")]
    public async Task DefinitivoEsperaONovoPreliminar_EDepoisEAceito()
    {
        ProcessoComCicloNovoAberto cenario = await CriarAsync(nameof(DefinitivoEsperaONovoPreliminar_EDepoisEAceito));

        using (HttpResponseMessage recusado = await cenario.PublicarAsync(cenario.DefinitivoDaFase))
        {
            CausaLida causa = (await DeAsync(recusado)).Causas.Should().ContainSingle().Which;
            causa.Codigo.Should().Be(PreliminarNaoPublicado);
            causa.Mensagem.Should().Contain("novo resultado preliminar");
        }

        await cenario.Processo.PublicarOItemAsync(cenario.PreliminarDaFase);
        Guid definitivo = await cenario.Processo.PublicarDepoisDosPrazosDeRecursoAsync(cenario.DefinitivoDaFase);

        (await cenario.ItemAsync(cenario.DefinitivoDaFase)).AtoId.Should().Be(definitivo);
    }

    [Fact(DisplayName = "A consulta e o envio respondem o mesmo sobre o que se pode publicar, antes do novo preliminar, com o prazo de recurso aberto e depois do fim dele")]
    public async Task ConsultaEEnvio_DaoAMesmaRespostaSobrePublicavel()
    {
        ProcessoComCicloNovoAberto cenario = await CriarAsync(nameof(ConsultaEEnvio_DaoAMesmaRespostaSobrePublicavel));
        await using HostComRelogioAdiantavel host = new(cenario.Processo.Api);
        ProcessoComCicloNovoAberto peloHost = cenario.Por(host.Client);
        List<bool> publicaveis = [];
        foreach (Guid item in new[] { cenario.DefinitivoDaFase, cenario.PreliminarDaFase, cenario.PreliminarDaFase, cenario.DefinitivoDaFase })
        {
            publicaveis.Add(await ConferirEnvioContraAConsultaAsync(peloHost, item));
        }

        await host.AvancarAteOFimDosPrazosAsync(cenario.Processo.ProcessoId);
        publicaveis.Add(await ConferirEnvioContraAConsultaAsync(peloHost, cenario.DefinitivoDaFase));
        publicaveis.Should().Equal(false, true, false, false, true);
    }

    [Fact(DisplayName = "Sem a permissão de publicar, o pedido é recusado como publicação prevista inexistente antes de ler o corpo, e nada muda no ciclo aberto")]
    public async Task SemPermissaoDePublicar_RecusaAntesDeLerOCorpoENadaMuda()
    {
        ProcessoComCicloNovoAberto cenario = await CriarAsync(nameof(SemPermissaoDePublicar_RecusaAntesDeLerOCorpoENadaMuda));
        await ConcederSoAConsultaAsync(_fixture.Factory.Services, cenario.Processo.ProcessoId, Diogo);
        ItemPrevistoLido itemAntes = await cenario.ItemAsync(cenario.PreliminarDaFase);
        IReadOnlyList<AtoLido> atosAntes = await cenario.AtosAsync();

        using HttpResponseMessage resposta = await PublicarComCorpoIlegivelAsync(cenario, Diogo);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, "quem não pode publicar recebe a recusa da publicação prevista, e não a do corpo ilegível");
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("A publicação prevista não foi encontrada.");
        (await cenario.ItemAsync(cenario.PreliminarDaFase)).Should().BeEquivalentTo(itemAntes);
        (await cenario.AtosAsync()).Should().BeEquivalentTo(atosAntes);
    }

    private Task<ProcessoComCicloNovoAberto> CriarAsync(string nome) => ProcessoComCicloNovoAberto.CriarAsync(_fixture, nome);

    /// <summary>Envia o item e confere que o resultado é o que a consulta, lida antes, previa; devolve se a consulta o dava como publicável.</summary>
    private static async Task<bool> ConferirEnvioContraAConsultaAsync(ProcessoComCicloNovoAberto cenario, Guid item)
    {
        ItemPrevistoLido consulta = await cenario.ItemAsync(item);
        using HttpResponseMessage envio = await cenario.PublicarAsync(item);

        if (consulta.PodePublicar)
        {
            envio.StatusCode.Should().Be(HttpStatusCode.Created, await envio.Content.ReadAsStringAsync());
        }
        else
        {
            await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(envio, CodigoDaRecusaDe(consulta.CodigoDoImpedimento!));
        }

        return consulta.PodePublicar;
    }

    private static string CodigoDaRecusaDe(string impedimento) => impedimento switch
    {
        "JA_PUBLICADO" => ProdutoJaPublicado,
        "PRELIMINAR_NAO_PUBLICADO" => PreliminarNaoPublicado,
        "PRAZO_DE_RECURSO_ABERTO" => "uniplus.selecao.ato_do_processo.prazo_de_recurso_aberto",
        _ => throw new InvalidOperationException($"Impedimento sem recusa conhecida: {impedimento}."),
    };

    internal static async Task ConcederSoAConsultaAsync(IServiceProvider servicos, Guid processoId, string contaId)
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(servicos, contaId);
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        Guid unidade = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ProcessosSeletivos.AsNoTracking()
            .Where(processo => processo.Id == processoId).Select(processo => processo.UnidadeAdministradoraOrigemId).SingleAsync();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(servicos, PermissaoSelecao.ProcessosAcompanhar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(servicos, contaId, perfil, EscopoDaConcessao.DaUnidade(unidade));
    }

    private static async Task<HttpResponseMessage> PublicarComCorpoIlegivelAsync(ProcessoComCicloNovoAberto cenario, string contaId)
    {
        using HttpRequestMessage pedido = new(
            HttpMethod.Post,
            new Uri($"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/produtos-previstos/{cenario.PreliminarDaFase}/publicacoes", UriKind.Relative))
        {
            Content = new StringContent("{ isto não é JSON", Encoding.UTF8, "application/json"),
        };
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, contaId);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));

        return await cenario.Processo.Client.SendAsync(pedido);
    }
}

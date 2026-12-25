namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>
/// Contra o host real, a publicação do resultado leva o cálculo do item e não corre junto com o cálculo dele: quem chega depois espera pela
/// trava do processo e decide com o que a primeira operação gravou.
/// </summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class PublicacaoComCalculoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string TravaDoProcesso = "selecao.processos_seletivos";

    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "Depois do preliminar, um dado muda, o definitivo é calculado e publicado sem parecer da banca, e o preliminar mantém o cálculo dele")]
    public async Task Publicar_PreliminarEDefinitivo_CadaUmComOSeuCalculo()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComBanca();
        using HttpClient cliente = host.CreateClient();
        await ExigirRecusaAsync(await PublicarAsync(cliente, cenario), cenario, PublicacaoDoResultadoErrorCodes.CalculoAusente);

        Guid doPreliminar = await _apoio.CalcularComPareceresAsync(host, cenario);
        Guid preliminar = await AtoAceitoAsync(await PublicarAsync(cliente, cenario));
        await _apoio.RenumerarAsync(cenario.Inscricoes[0], "UNI-99999999");
        Guid doDefinitivo = await CalcularAsync(host, cenario, HostComCalculoDeTeste.Definitivo.Id);
        Guid definitivo = await AtoAceitoAsync(await PublicarAsync(cliente, cenario, HostComCalculoDeTeste.Definitivo.Id));

        (await CalculosPorAtoAsync(cenario)).Should().BeEquivalentTo(
            new Dictionary<Guid, Guid> { [preliminar] = doPreliminar, [definitivo] = doDefinitivo });
    }

    [Fact(DisplayName = "Quando um dado muda depois do cálculo, a publicação é recusada até haver cálculo novo e pareceres sobre ele: os do anterior não valem")]
    public async Task Publicar_DadoMudouDepoisDoCalculo_ExigeCalcularDeNovo()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComBanca();
        using HttpClient cliente = host.CreateClient();
        await _apoio.CalcularComPareceresAsync(host, cenario);
        await _apoio.RenumerarAsync(cenario.Inscricoes[0], "UNI-99999999");

        await ExigirRecusaAsync(await PublicarAsync(cliente, cenario), cenario, PublicacaoDoResultadoErrorCodes.CalculoDesatualizado);
        Guid novo = await CalcularAsync(host, cenario);
        await ExigirRecusaAsync(await PublicarAsync(cliente, cenario), cenario, PublicacaoDoResultadoErrorCodes.InscricoesSemParecer);
        await _apoio.DarPareceresAsync(cenario, novo);
        Guid ato = await AtoAceitoAsync(await PublicarAsync(cliente, cenario));

        (await CalculosPorAtoAsync(cenario)).Should().BeEquivalentTo(new Dictionary<Guid, Guid> { [ato] = novo });
    }

    [Fact(DisplayName = "A publicação que esperou o cálculo decide com ele: é recusada sem os pareceres sobre ele e aceita depois deles")]
    public async Task Publicar_DuranteOCalculo_DecideComOCalculoNovo()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using CalculoParadoDeTeste calculo = new(fixture);
        await using WebApplicationFactory<HostAssemblyMarker> host = EsperaPelaTravaNoHost.Derivar(HostComBanca());
        using HttpClient cliente = host.CreateClient();

        await calculo.PedirAsync(cenario);
        Task<HttpResponseMessage> publicacao = PublicarAsync(cliente, cenario);
        await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, TravaDoProcesso);

        Guid calculado = await CalculoAceitoAsync(await calculo.ConcluirAsync());
        await ExigirRecusaAsync(await publicacao, cenario, PublicacaoDoResultadoErrorCodes.InscricoesSemParecer);
        await _apoio.DarPareceresAsync(cenario, calculado);
        Guid ato = await AtoAceitoAsync(await PublicarAsync(cliente, cenario));
        (await CalculosPorAtoAsync(cenario)).Should().BeEquivalentTo(new Dictionary<Guid, Guid> { [ato] = calculado });
    }

    [Fact(DisplayName = "O cálculo pedido durante a publicação espera por ela e não muda o cálculo que o ato publicou, nem o da correção dele, publicada sem novos pareceres")]
    public async Task Calcular_DuranteAPublicacao_NaoMudaOCalculoPublicado()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        RetencaoDaConfirmacao retencao = RetencaoDaConfirmacao.DaPublicacaoDoItem();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostQueSegura(retencao);
        using HttpClient cliente = host.CreateClient();
        Guid publicado = await _apoio.CalcularComPareceresAsync(host, cenario);
        retencao.Armar(cenario.Processo.ProcessoId, ChaveDoPreliminar());

        Task<HttpResponseMessage> publicacao = PublicarAsync(cliente, cenario);
        Task<Guid> outroCalculo = await CalcularEnquantoPublicaAsync(host, cenario, retencao);

        Guid ato = await AtoAceitoAsync(await publicacao);
        (await outroCalculo).Should().NotBe(publicado);
        Guid correcao = await AtoAceitoAsync(await PublicarAsync(cliente, cenario, opcoes: new(AtoCorrigidoId: ato, Motivo: "Erro de digitação")));
        (await CalculosPorAtoAsync(cenario)).Should().BeEquivalentTo(new Dictionary<Guid, Guid> { [ato] = publicado, [correcao] = publicado });
    }

    [Fact(DisplayName = "O preliminar sem parecer da banca é recusado, contando também a pessoa eliminada, e a resposta diz só quantas faltam")]
    public async Task Publicar_PreliminarSemParecer_DizSoAQuantidade()
    {
        Cenario cenario = await PrepararComASegundaPessoaAbaixoDoCorteAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComBanca(ConfiguracaoComCalculoDeTeste.ComCorteNaRedacao);
        using HttpClient cliente = host.CreateClient();
        Guid calculo = await CalcularAsync(host, cenario);
        (await EliminadasAsync(calculo)).Should().Equal(cenario.Inscricoes[1]);

        JsonElement problema = await ExigirRecusaAsync(
            await PublicarAsync(cliente, cenario), cenario, PublicacaoDoResultadoErrorCodes.InscricoesSemParecer);

        problema.GetProperty("code").GetString().Should().Be(PublicacaoDoResultadoErrorCodes.InscricoesSemParecer);
        problema.GetProperty("detail").GetString().Should().Be(Mensagem(2));
        problema.GetRawText().Should().NotContainAny([.. cenario.Inscricoes.Values.Select(static id => id.ToString()), .. await NumerosDasInscricoesAsync(cenario)]);
    }

    [Fact(DisplayName = "A falta de parecer sai junto com a política de divulgação não confirmada, na ordem das conferências")]
    public async Task Publicar_SemParecerNemPolitica_AcumulaNaOrdem()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComBanca();
        using HttpClient cliente = host.CreateClient();
        await CalcularAsync(host, cenario);

        JsonElement problema = await ExigirRecusaAsync(await PublicarAsync(cliente, cenario, opcoes: new(Confirma: false)),
            cenario, PublicacaoDoResultadoErrorCodes.InscricoesSemParecer);

        problema.GetProperty("errors").EnumerateArray().Select(static erro => erro.GetProperty("code").GetString()).Should().Equal(
            PublicacaoDoResultadoErrorCodes.InscricoesSemParecer, "uniplus.selecao.ato_do_processo.politica_de_divulgacao_nao_confirmada");
    }

    [Fact(DisplayName = "O processo publicado sem banca avaliadora da classificação publica o preliminar sem parecer nenhum")]
    public async Task Publicar_ProcessoSemBancaDaClassificacao_PublicaOPreliminar()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        using HttpClient cliente = host.CreateClient();
        Guid calculo = await CalcularAsync(host, cenario);

        Guid ato = await AtoAceitoAsync(await PublicarAsync(cliente, cenario));

        (await CalculosPorAtoAsync(cenario)).Should().BeEquivalentTo(new Dictionary<Guid, Guid> { [ato] = calculo });
    }

    [Fact(DisplayName = "A quantidade da recusa é a das pendentes que a consulta da banca devolve")]
    public async Task Publicar_ParecerSoDeUma_RecusaComAQuantidadeDaConsulta()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComBanca();
        using HttpClient cliente = host.CreateClient();
        Guid calculo = await CalcularAsync(host, cenario);
        IntegranteDaClassificacaoDeTeste integrante = await IntegranteDaClassificacaoDeTeste.DesignarAsync(fixture, host, _apoio, cenario);
        await CorpoAsync(await integrante.ParecerFavoravelAsync(calculo, cenario.Inscricoes[0]), HttpStatusCode.OK);

        JsonElement problema = await ExigirRecusaAsync(
            await PublicarAsync(cliente, cenario), cenario, PublicacaoDoResultadoErrorCodes.InscricoesSemParecer);

        int pendentes = await integrante.PendentesAsync(calculo);
        pendentes.Should().Be(1);
        problema.GetProperty("detail").GetString().Should().Be(Mensagem(pendentes));
    }

    [Fact(DisplayName = "A publicação pedida enquanto o parecer é gravado espera por ele e é aceita")]
    public async Task Publicar_DuranteOParecer_EsperaEPublica()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        RetencaoDaConfirmacao retencao = RetencaoDaConfirmacao.DoParecer();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostQueSegura(retencao);
        using HttpClient cliente = host.CreateClient();
        Guid calculo = await CalcularAsync(host, cenario);
        IntegranteDaClassificacaoDeTeste integrante = await IntegranteDaClassificacaoDeTeste.DesignarAsync(fixture, host, _apoio, cenario);
        retencao.Armar(cenario.Processo.ProcessoId);

        Task<HttpResponseMessage> parecer = integrante.ParecerFavoravelAsync(calculo, [.. cenario.Inscricoes.Values]);
        Task<HttpResponseMessage> publicacao = await PedirEnquantoRetidaAsync(() => PublicarAsync(cliente, cenario), retencao);

        await CorpoAsync(await parecer, HttpStatusCode.OK);
        await AtoAceitoAsync(await publicacao);
    }

    [Fact(DisplayName = "O parecer pedido enquanto o preliminar é publicado espera pela publicação e é recusado")]
    public async Task Emitir_DuranteAPublicacao_ERecusado()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        RetencaoDaConfirmacao retencao = RetencaoDaConfirmacao.DaPublicacaoDoItem();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostQueSegura(retencao);
        using HttpClient cliente = host.CreateClient();
        Guid calculo = await _apoio.CalcularComPareceresAsync(host, cenario);
        IntegranteDaClassificacaoDeTeste integrante = await IntegranteDaClassificacaoDeTeste.DesignarAsync(fixture, host, _apoio, cenario);
        retencao.Armar(cenario.Processo.ProcessoId, ChaveDoPreliminar());
        Task<HttpResponseMessage> publicacao = PublicarAsync(cliente, cenario);
        Task<HttpResponseMessage> parecer = await PedirEnquantoRetidaAsync(
            () => integrante.ParecerFavoravelAsync(calculo, cenario.Inscricoes[0]), retencao);

        await AtoAceitoAsync(await publicacao);
        (await CorpoAsync(await parecer, HttpStatusCode.Conflict)).GetRawText().Should().Contain(ParecerDaInscricaoErrorCodes.ResultadoJaPublicado);
    }

    // Com o corte de 400 na redação, a segunda pessoa sai eliminada.
    private async Task<Cenario> PrepararComASegundaPessoaAbaixoDoCorteAsync()
    {
        Cenario cenario = await _apoio.PrepararAsync();
        await _apoio.ImportarLinhasAsync(cenario, ArquivoDoInepSintetico.Linha(Pessoas[0], 1), LinhaDaSegundaPessoa(notaDeRedacao: "200"));
        await _apoio.ConfirmarNoBancoAsync(cenario);
        return cenario;
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComBanca(Func<ConfiguracaoPublicada, ConfiguracaoPublicada>? ajustar = null) =>
        HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, ajustar: ajustar, comBancaDaClassificacao: true);

    private WebApplicationFactory<HostAssemblyMarker> HostQueSegura(RetencaoDaConfirmacao retencao) =>
        EsperaPelaTravaNoHost.Derivar(HostComBanca()).WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(retencao))));

    /// <summary>Com a publicação retida, muda um dado, pede outro cálculo e só solta a publicação quando ele espera por ela.</summary>
    /// <returns>O cálculo em andamento, dentro de outra tarefa para o chamador não esperar por ele.</returns>
    private async Task<Task<Guid>> CalcularEnquantoPublicaAsync(
        WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, RetencaoDaConfirmacao retencao)
    {
        await retencao.AguardarRetidaAsync();
        await _apoio.RenumerarAsync(cenario.Inscricoes[0], "UNI-99999999");
        return await PedirEnquantoRetidaAsync(() => CalcularAsync(host, cenario), retencao);
    }

    /// <summary>Com a operação retida antes de confirmar, faz o outro pedido e só a solta quando ele espera por ela.</summary>
    /// <returns>O outro pedido em andamento, dentro de outra tarefa para o chamador não esperar por ele.</returns>
    private async Task<Task<T>> PedirEnquantoRetidaAsync<T>(Func<Task<T>> pedir, RetencaoDaConfirmacao retencao)
    {
        int quemSegura = await retencao.AguardarRetidaAsync();
        Task<T> pedido = pedir();
        await SessaoEsperandoBloqueio.AguardarBloqueadaPorAsync(fixture.Factory.Services, quemSegura, TravaDoProcesso);
        retencao.Liberar();
        return pedido;
    }

    private static string Mensagem(int semParecer) =>
        "O resultado preliminar não pode ser publicado: faltam pareceres da banca avaliadora da classificação. "
        + $"Inscrições sem parecer sobre o cálculo atual: {semParecer}. Quem integra a banca confere as pendentes na consulta "
        + "dos pareceres da classificação, com o filtro das que ainda precisam de parecer.";

    private static async Task<Guid> CalcularAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid? item = null) =>
        await CalculoAceitoAsync(await PedirAsync(host, cenario, item: item));

    private static async Task<Guid> CalculoAceitoAsync(HttpResponseMessage resposta) =>
        (await CorpoAsync(resposta, HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private Task<Guid[]> EliminadasAsync(Guid calculoId) => _apoio.NoBancoAsync(db => db.InscricoesNoCalculo.AsNoTracking()
        .Where(inscricao => inscricao.CalculoId == calculoId && inscricao.Sentido == SentidoDoMotivo.Desfavoravel)
        .Select(static inscricao => inscricao.InscricaoId).ToArrayAsync());

    private Task<string[]> NumerosDasInscricoesAsync(Cenario cenario) => _apoio.NoBancoAsync(db => db.Inscricoes.AsNoTracking()
        .Where(inscricao => inscricao.ProcessoSeletivoId == cenario.Processo.ProcessoId)
        .Select(static inscricao => inscricao.NumeroInscricao!).ToArrayAsync());

    private async Task<HttpResponseMessage> PublicarAsync(
        HttpClient cliente, Cenario cenario, Guid? item = null, PublicarProdutoDoEditalEndpointTests.OpcoesDaPublicacao? opcoes = null)
    {
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
            fixture.Factory, cenario.Processo.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");
        return await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            cliente, cenario.Processo.ProcessoId, item ?? HostComCalculoDeTeste.Resultado.Id, documento, opcoes);
    }

    private static async Task<Guid> AtoAceitoAsync(HttpResponseMessage resposta) =>
        (await CorpoAsync(resposta, HttpStatusCode.Created)).GetProperty("atoId").GetGuid();

    private async Task<JsonElement> ExigirRecusaAsync(HttpResponseMessage resposta, Cenario cenario, string codigo)
    {
        JsonElement problema = await CorpoAsync(resposta, HttpStatusCode.UnprocessableEntity);

        problema.GetRawText().Should().Contain(codigo);
        (await _apoio.NoBancoAsync(db => db.AtosDoProcesso.AnyAsync(ato => ato.ProcessoSeletivoId == cenario.Processo.ProcessoId && ato.ItemDoEdital != null)))
            .Should().BeFalse("a publicação recusada não grava ato");
        return problema;
    }

    private Task<Dictionary<Guid, Guid>> CalculosPorAtoAsync(Cenario cenario) => _apoio.NoBancoAsync(db => db.PublicacoesDoCalculo.AsNoTracking()
        .Where(publicacao => publicacao.ProcessoSeletivoId == cenario.Processo.ProcessoId)
        .ToDictionaryAsync(static publicacao => publicacao.AtoDoProcessoId, static publicacao => publicacao.CalculoId));

    private static string ChaveDoPreliminar() =>
        IdentidadeDoItemDoEdital.Dos([FaseDoResultadoDeTeste.Fase], [])[HostComCalculoDeTeste.Resultado.Id].Chave;
}

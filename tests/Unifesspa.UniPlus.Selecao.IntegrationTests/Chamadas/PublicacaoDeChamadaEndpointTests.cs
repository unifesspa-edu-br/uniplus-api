namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static CenarioDaPublicacaoDeChamada;

/// <summary>A publicação da chamada com a lista, pela rota do Ingresso, sobre um processo publicado pela Seleção.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PublicacaoDeChamadaEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "POST publica a chamada com a lista e a versão lida; a mesma chave não publica de novo")]
    public async Task Post_ListaValida_201EGravaUmaVez()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "lista válida");
        object pedido = Pedido(1, cenario.Convocado(PrimeiroNumero, 1), cenario.Convocado(SegundoNumero, 2));
        string chave = Guid.CreateVersion7().ToString("N");

        using HttpResponseMessage primeira = await cenario.PublicarAsync(pedido, chave);
        using HttpResponseMessage repetida = await cenario.PublicarAsync(pedido, chave);

        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        JsonElement corpo = await primeira.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("totalDeConvocados").GetInt32().Should().Be(2);
        Chamada gravada = (await cenario.ChamadasAsync()).Should().ContainSingle().Subject;
        gravada.Id.Should().Be(corpo.GetProperty("id").GetGuid());
        gravada.VersaoConfiguracaoId.Should().Be(await cenario.VersaoVigenteAsync());
        gravada.Convocacoes.Should().HaveCount(2).And.OnlyContain(c => c.GrupoDeVagasDeOrigem.Oferta != null);
    }

    [Fact(DisplayName = "POST com uma pessoa recusada devolve 422 e não grava nada")]
    public async Task Post_UmaRecusa_NaoGravaNada()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "recusa");
        object pedido = Pedido(1, cenario.Convocado(PrimeiroNumero, 1), cenario.Convocado("999999", 2));

        using HttpResponseMessage resposta = await cenario.PublicarAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Causas.Should().ContainSingle(c =>
            c.Codigo == "uniplus.ingresso.convocacao.inscricao_nao_encontrada" && c.Campo == "convocados[1].numeroInscricao");
        (await cenario.ChamadasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "POST com caractere nulo no número da inscrição recusa só o item dele, como inscrição não encontrada")]
    public async Task Post_NumeroComCaractereNulo_ApontaSoOItem()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "caractere nulo");
        object pedido = Pedido(1, cenario.Convocado(PrimeiroNumero, 1), cenario.Convocado("000\u0000902", 2));

        using HttpResponseMessage resposta = await cenario.PublicarAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        (await RecusaLida.DeAsync(resposta)).Causas.Should().ContainSingle(c =>
            c.Codigo == "uniplus.ingresso.convocacao.inscricao_nao_encontrada" && c.Campo == "convocados[1].numeroInscricao");
        (await cenario.ChamadasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "POST com inscrição cancelada na lista recusa, aponta a posição dela e não grava nada")]
    public async Task Post_InscricaoCancelada_ApontaENaoGrava()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "cancelada");
        await cenario.SemearCanceladaAsync("000903");
        object pedido = Pedido(1, cenario.Convocado(PrimeiroNumero, 1), cenario.Convocado("000903", 2));

        using HttpResponseMessage resposta = await cenario.PublicarAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await RecusaLida.DeAsync(resposta)).Causas.Should().ContainSingle(c =>
            c.Codigo == "uniplus.ingresso.convocacao.inscricao_nao_encontrada" && c.Campo == "convocados[1].numeroInscricao");
        (await cenario.ChamadasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "POST sem login é 401, e sem permissão responde o mesmo 404 de fase inexistente")]
    public async Task Post_SemAcesso_401Ou404()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "acesso");
        object pedido = Pedido(1, cenario.Convocado(PrimeiroNumero, 1));

        using HttpResponseMessage anonima = await cenario.PublicarAsync(pedido, conta: null);
        using HttpResponseMessage semPermissao = await cenario.PublicarAsync(pedido, conta: "conta-sem-permissao");
        using HttpResponseMessage faseInexistente = await cenario.PublicarAsync(pedido, faseId: Guid.CreateVersion7());

        anonima.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        semPermissao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        faseInexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await cenario.ChamadasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "Duas publicações simultâneas do mesmo número: uma grava e a outra recebe 409")]
    public async Task Post_MesmoNumeroAoMesmoTempo_201E409()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "disputa");
        cenario.Retencao.Armar();
        Task<HttpResponseMessage> primeira = cenario.PublicarAsync(Pedido(1, cenario.Convocado(PrimeiroNumero, 1)));
        int pid = await cenario.Retencao.AguardarRetidaAsync();

        // A segunda não enxerga a chamada ainda não confirmada e para no índice único.
        Task<HttpResponseMessage> segunda = cenario.PublicarAsync(Pedido(1, cenario.Convocado(SegundoNumero, 1)));
        await cenario.AguardarEsperaAsync(pid, "%ingresso.chamadas%");
        cenario.Retencao.Liberar();

        using HttpResponseMessage vencedora = await primeira;
        using HttpResponseMessage perdedora = await segunda;
        vencedora.StatusCode.Should().Be(HttpStatusCode.Created);
        perdedora.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement recusa = await perdedora.Content.ReadFromJsonAsync<JsonElement>();
        recusa.GetProperty("code").GetString().Should().Be("uniplus.ingresso.chamada.numero_ja_usado");
        (await cenario.ChamadasAsync()).Should().ContainSingle();
    }

    [Fact(DisplayName = "A chamada publicada passa a ser vista pela retificação, na fase dela")]
    public async Task Post_ChamadaPublicada_ERetificacaoAEnxerga()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "retirada da fase");
        (FasesIniciadas antes, FaseCronograma fase) = await cenario.FasesIniciadasAsync();

        using HttpResponseMessage publicada = await cenario.PublicarAsync(Pedido(1, cenario.Convocado(PrimeiroNumero, 1)));

        publicada.StatusCode.Should().Be(HttpStatusCode.Created, await publicada.Content.ReadAsStringAsync());
        antes.TemChamada(fase).Should().BeFalse();
        (await cenario.FasesIniciadasAsync()).Iniciadas.TemChamada(fase).Should().BeTrue();
    }

    [Fact(DisplayName = "A retificação não retira a fase com chamada publicada, ainda que o período não tenha começado")]
    public async Task Retificar_RetirandoAFaseDaChamada_Recusa()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "fase com chamada");

        using HttpResponseMessage resposta = await RetificarSemAFaseAsync(cenario, "fase_habilitacao", "HABILITACAO");

        (await RecusaLida.DeAsync(resposta)).Causas.Should().Contain(
            causa => causa.Codigo == "uniplus.selecao.fase_cronograma.fase_iniciada_nao_sai_do_cronograma");
    }

    [Fact(DisplayName = "A chamada publicada numa fase não impede a retificação de retirar outra que não começou")]
    public async Task Retificar_RetirandoOutraFase_Aceita()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "outra fase");

        using HttpResponseMessage resposta = await RetificarSemAFaseAsync(cenario, "fase_ensalamento", formulario: null);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<HttpResponseMessage> RetificarSemAFaseAsync(
        CenarioDaPublicacaoDeChamada cenario, string fase, string? formulario)
    {
        using HttpResponseMessage publicada = await cenario.PublicarAsync(Pedido(1, cenario.Convocado(PrimeiroNumero, 1)));
        publicada.StatusCode.Should().Be(HttpStatusCode.Created, await publicada.Content.ReadAsStringAsync());
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario.Publicado);
        JsonArray fases = configuracao["cronograma"]!["fases"]!.AsArray();
        fases.Remove(fases.Single(item => item!["chave"]!.GetValue<string>() == fase));
        if (formulario is not null)
        {
            JsonArray formularios = configuracao["formularios"]!.AsArray();
            formularios.Remove(formularios.Single(item => item!["codigo"]!.GetValue<string>() == formulario));
        }

        return await ApoioDaRetificacaoDeFases.EnviarAsync(cenario.Publicado, configuracao);
    }

    [Fact(DisplayName = "A retificação espera a chamada, que fica com a versão que leu; a chamada seguinte usa a nova")]
    public async Task Post_ComRetificacaoEmSeguida_CadaChamadaFicaComASuaVersao()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "retificação");
        Guid versaoAnterior = await cenario.VersaoVigenteAsync();
        Guid documento = await cenario.Publicado.SemearDocumentoAsync();
        cenario.Retencao.Armar();
        Task<HttpResponseMessage> primeira = cenario.PublicarAsync(Pedido(1, cenario.Convocado(PrimeiroNumero, 1)));
        int pid = await cenario.Retencao.AguardarRetidaAsync();

        Task<Result> retificacao = cenario.Publicado.RetificarAsync(documento);
        await cenario.AguardarEsperaAsync(pid, "%selecao.processos_seletivos%");
        cenario.Retencao.Liberar();

        using HttpResponseMessage publicada = await primeira;
        publicada.StatusCode.Should().Be(HttpStatusCode.Created);
        (await retificacao).IsSuccess.Should().BeTrue();
        Guid versaoNova = await cenario.VersaoVigenteAsync();
        versaoNova.Should().NotBe(versaoAnterior);
        using HttpResponseMessage seguinte = await cenario.PublicarAsync(Pedido(2, cenario.Convocado(SegundoNumero, 1)));
        seguinte.StatusCode.Should().Be(HttpStatusCode.Created, await seguinte.Content.ReadAsStringAsync());
        (await cenario.ChamadasAsync()).Select(c => c.VersaoConfiguracaoId).Should()
            .Equal(versaoAnterior, versaoNova);
    }
}

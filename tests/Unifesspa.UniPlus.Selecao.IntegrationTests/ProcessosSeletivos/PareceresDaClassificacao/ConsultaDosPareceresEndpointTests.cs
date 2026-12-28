namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
public sealed class ConsultaDosPareceresEndpointTests(CascadingFixture fixture)
{
    private const string Texto = "Fundamentação fictícia reservada da banca";

    [Fact]
    public async Task Listar_ComInscricoes_LeAConfiguracaoPeloCodecDaConsulta()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarParaConsultaAsync(fixture);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(await banca.Cenario.InscreverAsync(6));
        string conta = await banca.IntegranteAsync();
        int leiturasAntes = banca.LeiturasDoCodec;

        JsonElement lista = await LerAsync(banca, conta, $"?calculoId={calculo.Id}");

        lista.GetArrayLength().Should().Be(6);
        banca.LeiturasDoCodec.Should().BeGreaterThan(leiturasAntes);
    }

    [Fact(DisplayName = "A banca vê a situação, dá o parecer a um grupo de causas inteiro e vê os totais mudarem")]
    public async Task Consultar_DaSituacaoAoParecerDoGrupo_AtualizaOsTotais()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarParaConsultaAsync(fixture);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(await banca.Cenario.InscreverAsync(9), soPelaRedacao: 1);
        string conta = await banca.IntegranteAsync();
        JsonElement antes = await SituacaoDoPreliminarAsync(banca, conta);
        JsonElement grupo = antes.GetProperty("gruposDeCausas").EnumerateArray().First();

        JsonElement doGrupo = await LerAsync(banca, conta, $"/identificadores?calculoId={calculo.Id}&grupoDeCausas={grupo.GetProperty("grupo").GetString()}");
        using HttpResponseMessage parecer = await banca.DesfavoravelAsync(conta, calculo, Texto, Ids(doGrupo));

        parecer.StatusCode.Should().Be(HttpStatusCode.OK, await parecer.Content.ReadAsStringAsync());
        (antes.GetProperty("aceitaParecer").GetBoolean(), antes.GetProperty("aceitaApontamento").GetBoolean()).Should().Be((true, true));
        antes.GetProperty("motivos").GetArrayLength().Should().Be(2);
        Totais(antes).Should().Be((9, 0, 9, 0));
        Totais(await SituacaoDoPreliminarAsync(banca, conta)).Should().Be((9, 3, 6, 0));
    }

    [Fact(DisplayName = "Sem cálculo, a situação não traz totais e não aceita parecer")]
    public async Task Situacao_SemCalculo_NaoAceitaParecer()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarParaConsultaAsync(fixture);

        JsonElement[] resultados = [.. (await LerAsync(banca, await banca.IntegranteAsync(), "/situacao")).EnumerateArray()];

        resultados.Should().HaveCount(2, "a etapa publica o resultado preliminar e o definitivo").And.AllSatisfy(static resultado =>
        {
            resultado.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("NAO_CALCULADA");
            resultado.GetProperty("aceitaParecer").GetBoolean().Should().BeFalse();
            resultado.GetProperty("aceitaApontamento").GetBoolean().Should().BeFalse();
            resultado.GetProperty("calculo").ValueKind.Should().Be(JsonValueKind.Null);
            resultado.GetProperty("totais").ValueKind.Should().Be(JsonValueKind.Null);
        });
    }

    [Fact(DisplayName = "A lista mostra o resultado de cada curso, as causas por extenso e o parecer, sem o texto nem as edições")]
    public async Task Listar_ComParecer_MostraOResultadoDoCurso()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarParaConsultaAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        string conta = await banca.IntegranteAsync();
        using HttpResponseMessage parecer = await banca.DesfavoravelAsync(conta, calculo, Texto, pessoas[5]);

        JsonElement lista = await LerAsync(banca, conta, $"?calculoId={calculo.Id}");

        lista.EnumerateArray().Select(Numero).Should().BeInAscendingOrder(StringComparer.Ordinal).And.HaveCount(6);
        DeveMostrarSoOPrevisto(lista.EnumerateArray().Single(item => Id(item) == pessoas[5]));
        DeveMostrarAVagaRemanejada(lista.EnumerateArray().Single(item => Id(item) == pessoas[3]));
        DeveMostrarAListaDeEspera(lista.EnumerateArray().Single(item => Id(item) == pessoas[4]));
        lista.GetRawText().Should().NotContain(Texto);
    }

    private static void DeveMostrarSoOPrevisto(JsonElement eliminada)
    {
        eliminada.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(
            "inscricaoId", "numeroInscricao", "sentido", "grupoDeCausas", "causas", "cursos", "parecer");
        eliminada.GetProperty("cursos")[0].EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(
            "ofertaCursoOrigemId", "opcao", "nome", "eliminada", "posicao", "notaFinal", "notaSemAcrescimo", "acrescimoAplicado", "situacao",
            "modalidades", "vaga", "colocacoesNaListaDeEspera", "desempate", "empateSemCriterio", "causas");
        eliminada.GetProperty("causas").EnumerateArray().Select(static causa => causa.GetProperty("codigo").GetString())
            .Should().Equal("ELIMINACAO_FALTA_EM_DIA_DE_PROVA_ENEM", "ELIMINACAO_CORTE_EM_AREA", "SEM_RESULTADO");
        eliminada.GetProperty("parecer").GetProperty("temTextoComplementar").GetBoolean().Should().BeTrue();
    }

    private static void DeveMostrarAVagaRemanejada(JsonElement comVaga)
    {
        JsonElement vaga = comVaga.GetProperty("cursos")[0].GetProperty("vaga");
        vaga.GetProperty("modalidadeDaVaga").GetProperty("codigo").GetString().Should().Be("LB_Q");
        vaga.GetProperty("modalidadeUtilizada").GetProperty("codigo").GetString().Should().Be("LI_EP");
    }

    private static void DeveMostrarAListaDeEspera(JsonElement naEspera) =>
        naEspera.GetProperty("cursos")[0].GetProperty("colocacoesNaListaDeEspera").EnumerateArray()
            .Select(static item => item.GetProperty("modalidade").GetProperty("codigo").GetString()).Should().Equal("LI_EP", "AC");

    [Fact(DisplayName = "Outro integrante da mesma banca relê o texto, e o acesso fica registrado sem o número nem o texto")]
    public async Task Reler_MesmaBanca_DevolveOTextoERegistra()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarParaConsultaAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        using HttpResponseMessage parecer = await banca.DesfavoravelAsync(await banca.IntegranteAsync(), calculo, Texto, pessoas[5]);
        string outro = await banca.IntegranteAsync();

        JsonElement relido = await LerAsync(banca, outro, $"/{pessoas[5]}?calculoId={calculo.Id}");

        relido.GetProperty("textoComplementar").GetString().Should().Be(Texto);
        relido.GetProperty("cursos")[0].GetProperty("edicoes").EnumerateArray().Should().HaveCount(2);
        banca.AcessosAsInscricoes(outro).Should().ContainSingle().Which.InscricaoId.Should().Be(pessoas[5]);
        JsonSerializer.Serialize(banca.AcessosAsInscricoes(outro)).Should().NotContain(Numero(relido)).And.NotContain(Texto);
        using HttpResponseMessage desconhecida = await banca.ConsultarAsync(outro, $"/{Guid.NewGuid()}?calculoId={calculo.Id}");
        desconhecida.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Revogar a designação corta o acesso no pedido seguinte")]
    public async Task Consultar_DesignacaoRevogada_NaoEncontrado()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarParaConsultaAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        string conta = await banca.ComPermissaoAsync();
        DesignacaoNaBanca designacao = await banca.DesignarAsync(conta);
        await LerAsync(banca, conta, $"?calculoId={calculo.Id}");
        await RevogarAsync(banca.Cenario.Contexto, designacao);

        foreach (string complemento in (string[])["/situacao", $"?calculoId={calculo.Id}", $"/identificadores?calculoId={calculo.Id}", $"/{pessoas[5]}?calculoId={calculo.Id}"])
        {
            using HttpResponseMessage resposta = await banca.ConsultarAsync(conta, complemento);
            resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, complemento);
        }
    }

    private static async Task RevogarAsync(UniPlusDbContext contexto, DesignacaoNaBanca designacao)
    {
        contexto.ChangeTracker.Clear();
        DesignacaoNaBanca viva = await contexto.Set<DesignacaoNaBanca>().SingleAsync(d => d.Id == designacao.Id);
        viva.Revogar(new PessoaDaBanca(TestAuthHandler.DefaultIssuer, "autora-da-portaria"), DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        await contexto.SaveChangesAsync();
    }

    [Fact(DisplayName = "Com um cálculo mais recente, a lista do anterior é recusada e os pareceres dele deixam de valer")]
    public async Task Listar_CalculoRefeito_ConflitoEDeixaDeValer()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarParaConsultaAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao anterior = await banca.Cenario.CalcularAsync(pessoas);
        string conta = await banca.IntegranteAsync();
        using HttpResponseMessage parecer = await banca.FavoravelAsync(conta, anterior, pessoas[..5]);
        CalculoDaClassificacao atual = await banca.Cenario.CalcularAsync(pessoas);

        using HttpResponseMessage recusada = await banca.ConsultarAsync(conta, $"?calculoId={anterior.Id}");

        recusada.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await recusada.Content.ReadAsStringAsync()).Should().Contain(ParecerDaClassificacaoErrorCodes.CalculoSubstituido);
        Totais(await SituacaoDoPreliminarAsync(banca, conta)).Should().Be((6, 0, 1, 5));
        Ids(await LerAsync(banca, conta, $"/identificadores?calculoId={atual.Id}&situacaoDoParecer=DEIXOU_DE_VALER")).Should().BeEquivalentTo(pessoas[..5]);
    }

    [Theory(DisplayName = "O filtro com código que não existe é recusado")]
    [InlineData("sentido=OUTRO")]
    [InlineData("situacaoDoParecer=OUTRA")]
    public async Task Listar_FiltroInvalido_Recusa(string filtro)
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarParaConsultaAsync(fixture);

        using HttpResponseMessage resposta = await banca.ConsultarAsync(await banca.IntegranteAsync(), $"?calculoId={Guid.NewGuid()}&{filtro}");

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact(DisplayName = "As páginas dos pendentes seguem do mesmo lugar depois de um parecer, e cada acesso fica registrado")]
    public async Task Listar_ParecerEntreDuasPaginas_NaoPulaNemRepete()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarParaConsultaAsync(fixture);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(await banca.Cenario.InscreverAsync(5 + 1));
        string conta = await banca.IntegranteAsync();
        using HttpResponseMessage primeira = await banca.ConsultarAsync(conta, $"?calculoId={calculo.Id}&situacaoDoParecer=PENDENTE&sentido=FAVORAVEL&limit=2");
        Guid[] daPrimeira = Ids(await CorpoAsync(primeira));
        banca.AcessosAsInscricoes(conta).Select(static registro => registro.InscricaoId!.Value).Should().BeEquivalentTo(daPrimeira);
        using HttpResponseMessage parecer = await banca.FavoravelAsync(conta, calculo, daPrimeira);

        Guid[] daSegunda = Ids(await LerAsync(banca, conta, "?" + ConsultaSeguinte(primeira)));

        daSegunda.Should().HaveCount(2).And.NotIntersectWith(daPrimeira);
        banca.AcessosAsInscricoes(conta).Select(static registro => registro.InscricaoId!.Value).Should().BeEquivalentTo([.. daPrimeira, .. daSegunda]);
    }

    private static async Task<JsonElement> SituacaoDoPreliminarAsync(BancaDoParecerPeloEndpoint banca, string conta) =>
        (await LerAsync(banca, conta, "/situacao")).EnumerateArray().Single(resultado => resultado.GetProperty("produtoId").GetGuid() == banca.Cenario.ProdutoId);

    private static string ConsultaSeguinte(HttpResponseMessage pagina)
    {
        string link = pagina.Headers.GetValues("Link").SelectMany(static valor => valor.Split(',')).Single(static parte => parte.Contains("rel=\"next\"", StringComparison.Ordinal));
        return link[(link.IndexOf('?', StringComparison.Ordinal) + 1)..link.IndexOf('>', StringComparison.Ordinal)];
    }

    private static async Task<JsonElement> LerAsync(BancaDoParecerPeloEndpoint banca, string conta, string complemento)
    {
        using HttpResponseMessage resposta = await banca.ConsultarAsync(conta, complemento);
        return await CorpoAsync(resposta);
    }

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        using JsonDocument documento = JsonDocument.Parse(corpo);
        return documento.RootElement.Clone();
    }

    private static Guid Id(JsonElement item) => item.GetProperty("inscricaoId").GetGuid();

    private static Guid[] Ids(JsonElement lista) => [.. lista.EnumerateArray().Select(Id)];

    private static string Numero(JsonElement item) => item.GetProperty("numeroInscricao").GetString()!;

    private static (int, int, int, int) Totais(JsonElement situacao)
    {
        JsonElement totais = situacao.GetProperty("totais");
        return (totais.GetProperty("inscricoes").GetInt32(), totais.GetProperty("comParecerQueVale").GetInt32(),
            totais.GetProperty("semParecer").GetInt32(), totais.GetProperty("parecerDeixouDeValer").GetInt32());
    }
}

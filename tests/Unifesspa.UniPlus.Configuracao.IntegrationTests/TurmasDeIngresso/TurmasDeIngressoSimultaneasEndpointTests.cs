namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.ProtecaoDoCatalogo;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso.ApoioDosEndpointsDeTurmaDeIngresso;

/// <summary>
/// Dois cadastros que chegam ao mesmo tempo: a trava da oferta os faz passar um de cada vez, e o segundo vê a turma que o
/// primeiro gravou. O cruzamento é garantido: uma conexão à parte segura a linha da oferta até os dois pedidos estarem
/// parados esperando por ela, e só então a libera.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class TurmasDeIngressoSimultaneasEndpointTests
{
    private readonly ApoioDosEndpointsDeTurmaDeIngresso _apoio;

    public TurmasDeIngressoSimultaneasEndpointTests(ConfiguracaoEndpointFixture fixture) => _apoio = new ApoioDosEndpointsDeTurmaDeIngresso(fixture);

    [Fact(DisplayName = "Dois cadastros de 20 vagas com limite de 30: um é 201 e o outro 422 na soma, e só uma turma fica gravada")]
    public async Task DoisCadastros_SomaAcimaDoLimite_UmSoPassa()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(30);

        HttpStatusCode[] status = await CadastrarJuntosAsync(ofertaId, Corpo(numero: 1, nome: "A", vagas: 20), Corpo(numero: 2, nome: "B", vagas: 20));

        status.Order().Should().Equal(HttpStatusCode.Created, HttpStatusCode.UnprocessableEntity);
        (await _apoio.TurmasDaListaAsync(ofertaId)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Dois cadastros com o mesmo número: um é 201 e o outro 409, e só uma turma fica gravada")]
    public async Task DoisCadastros_MesmoNumero_UmSoPassa()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);

        HttpStatusCode[] status = await CadastrarJuntosAsync(ofertaId, Corpo(numero: 1, nome: "A"), Corpo(numero: 1, nome: "B", periodo: 4));

        status.Order().Should().Equal(HttpStatusCode.Created, HttpStatusCode.Conflict);
        (await _apoio.TurmasDaListaAsync(ofertaId)).Should().ContainSingle();
    }

    private async Task<HttpStatusCode[]> CadastrarJuntosAsync(Guid ofertaId, object primeiro, object segundo)
    {
        await using TravaDaLinhaDoItem trava = await TravaDaLinhaDoItem.TravarAsync(_apoio.Fixture.Factory, "OFERTA_DE_CURSO", ofertaId);
        Task<HttpStatusCode> um = EnviarAsync(ofertaId, primeiro);
        Task<HttpStatusCode> outro = EnviarAsync(ofertaId, segundo);
        await trava.EsperarNaFilaAsync(Task.WhenAny(um, outro), 2);
        await trava.LiberarAsync();

        return await Task.WhenAll(um, outro);
    }

    private async Task<HttpStatusCode> EnviarAsync(Guid ofertaId, object corpo)
    {
        using HttpResponseMessage resposta = await _apoio.CadastrarAsync(ofertaId, corpo);
        return resposta.StatusCode;
    }

}

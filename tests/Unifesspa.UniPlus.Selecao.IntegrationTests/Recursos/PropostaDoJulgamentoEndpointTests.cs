namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

/// <summary>A banca registra a proposta pela API inteira, com permissão, designação, trava e banco.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PropostaDoJulgamentoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A presidência propõe, a banca vota contra, encerra e indefere, tudo pela API")]
    public async Task ProporEIndeferir()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);

        using HttpResponseMessage resposta = await cenario.RegistrarPropostaAsync(cenario.Presidencia);
        string corpo = await resposta.Content.ReadAsStringAsync();

        (resposta.StatusCode, resposta.Headers.CacheControl?.NoStore).Should().Be((HttpStatusCode.Created, true), corpo);
        resposta.Headers.Location!.ToString().Should().EndWith(cenario.Rota);
        using JsonDocument recibo = JsonDocument.Parse(corpo);
        recibo.RootElement.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo("id", "melhora");
        recibo.RootElement.GetProperty("melhora").GetBoolean().Should().BeFalse();
        await IndeferirAsync(cenario, recibo.RootElement.GetProperty("id").GetGuid());
    }

    [Theory(DisplayName = "Na matéria que decide a situação, a proposta já melhora: aprovada, não se devolve e se defere")]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental)]
    [InlineData(TipoMotivoDeDecisao.HomologacaoDasInscricoes)]
    public async Task MateriaDeSituacao_Defere(TipoMotivoDeDecisao materia)
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, materia: materia);

        JsonElement recibo = await LerAsync(cenario.RegistrarPropostaAsync(cenario.Presidencia), HttpStatusCode.Created);

        recibo.GetProperty("melhora").GetBoolean().Should().BeTrue();
        await DeferirAsync(cenario, recibo.GetProperty("id").GetGuid());
    }

    [Theory(DisplayName = "Notas ou melhora no corpo são recusadas, e nenhuma proposta é registrada")]
    [InlineData("notas")]
    [InlineData("melhora")]
    public async Task CampoNaoAceito_Recusa(string campo)
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Dictionary<string, object> corpo = new(StringComparer.Ordinal) { [campo] = true };

        await ExigirRecusaAsync(cenario.RegistrarPropostaAsync(cenario.Presidencia, corpo), HttpStatusCode.BadRequest, "uniplus.requisicao.malformada");

        (await cenario.JulgamentoGravadoAsync()).Propostas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A mesma chave repete a resposta e não registra uma segunda proposta")]
    public async Task MesmaChave_NaoRegistraOutra()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        string chave = Guid.NewGuid().ToString();

        JsonElement primeira = await LerAsync(cenario.RegistrarPropostaAsync(cenario.Presidencia, chave: chave), HttpStatusCode.Created);
        JsonElement repetida = await LerAsync(cenario.RegistrarPropostaAsync(cenario.Presidencia, chave: chave), HttpStatusCode.Created);

        repetida.GetProperty("id").GetGuid().Should().Be(primeira.GetProperty("id").GetGuid());
        (await cenario.JulgamentoGravadoAsync()).Propostas.Should().ContainSingle();
    }

    [Fact(DisplayName = "A proposta nova substitui a que está em votação, e quem vota na anterior é avisado de que ela mudou")]
    public async Task PropostaNova_SubstituiAAnterior()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid anterior = await cenario.PropostaRegistradaAsync(cenario.Presidencia);
        await LerAsync(cenario.VotarAsync(cenario.Integrante, anterior, "FAVORAVEL"), HttpStatusCode.Created);

        Guid nova = await cenario.PropostaRegistradaAsync(cenario.Vice);

        await ExigirRecusaAsync(cenario.VotarAsync(cenario.Integrante, anterior, "FAVORAVEL"),
            HttpStatusCode.Conflict, JulgamentoDeRecursoErrorCodes.PropostaMudou);
        PropostaDoJulgamento atual = await cenario.PropostaGravadaAsync();
        (atual.Id, atual.Numero, atual.Votos.Count, atual.RegistradaPor).Should().Be((nova, 2, 0, cenario.Vice.Pessoa.ContaId));
    }

    [Fact(DisplayName = "O integrante que não conduz não registra proposta, mesmo com a permissão")]
    public async Task Integrante_NaoPropoe()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);

        await LerAsync(cenario.RegistrarPropostaAsync(cenario.Integrante), HttpStatusCode.NotFound);

        (await cenario.JulgamentoGravadoAsync()).Propostas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem está inscrito no processo é impedido de registrar proposta, mesmo na presidência")]
    public async Task Inscrita_Impedida()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        await cenario.Processo.InscreverAsync(cenario.Presidencia.Pessoa);

        await ExigirRecusaAsync(cenario.RegistrarPropostaAsync(cenario.Presidencia),
            HttpStatusCode.Forbidden, "uniplus.auth.impedido_por_inscricao_no_processo");

        (await cenario.JulgamentoGravadoAsync()).Propostas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com o prazo de recurso em curso a proposta é recusada, e a banca incompleta não soma recusa")]
    public async Task PrazoEmCurso_Recusa()
    {
        await using CenarioDaVotacaoPelaApi cenario = await SoComAPresidenciaAsync(fixture, DateTimeOffset.UtcNow.AddDays(1));

        JsonElement recusa = await LerAsync(cenario.RegistrarPropostaAsync(cenario.Presidencia), HttpStatusCode.UnprocessableEntity);

        recusa.GetProperty("code").GetString().Should().Be(JulgamentoDeRecursoErrorCodes.PrazoEmCurso);
        recusa.TryGetProperty("errors", out _).Should().BeFalse("a banca incompleta não soma uma segunda recusa");
    }

    [Fact(DisplayName = "O julgamento encaminhado a outra banca não recebe proposta da anterior")]
    public async Task EncaminhadoAOutraBanca_NaoEncontrado()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        await cenario.EncaminharAOutraBancaAsync();

        await ExigirRecusaAsync(cenario.RegistrarPropostaAsync(cenario.Presidencia),
            HttpStatusCode.NotFound, JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado);
    }

    private static async Task DeferirAsync(CenarioDaVotacaoPelaApi cenario, Guid proposta)
    {
        await cenario.AprovarAsync(proposta);
        await ExigirRecusaAsync(cenario.DevolverAsync(cenario.Presidencia, proposta),
            HttpStatusCode.Conflict, JulgamentoDeRecursoErrorCodes.VotacaoEncerrada);
        Guid motivo = await cenario.EscolherMotivoAsync();

        await LerAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo), HttpStatusCode.Created);
    }

    private static async Task IndeferirAsync(CenarioDaVotacaoPelaApi cenario, Guid proposta)
    {
        await LerAsync(cenario.VotarAsync(cenario.Presidencia, proposta, "DESFAVORAVEL"), HttpStatusCode.Created);
        await LerAsync(cenario.VotarAsync(cenario.Integrante, proposta, "DESFAVORAVEL"), HttpStatusCode.Created);
        await LerAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta), HttpStatusCode.Created);
        Guid motivo = await cenario.EscolherMotivoAsync(SentidoDoMotivo.Desfavoravel);

        await LerAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo), HttpStatusCode.Created);

        (await cenario.JulgamentoGravadoAsync()).Decisao!.Sentido.Should().Be(SentidoDoMotivo.Desfavoravel);
    }
}

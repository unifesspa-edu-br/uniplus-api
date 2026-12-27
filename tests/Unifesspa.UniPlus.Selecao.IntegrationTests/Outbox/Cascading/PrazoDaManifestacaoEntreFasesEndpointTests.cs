namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaManifestacaoDoCandidatoNoEndpoint;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoPrazoDaManifestacaoNoEndpoint;

/// <summary>
/// Com duas fases organizadas em chamadas, de unidades diferentes, a unidade de uma não altera nem lê o prazo e as
/// confirmações da chamada de mesmo número da outra.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class PrazoDaManifestacaoEntreFasesEndpointTests(CascadingFixture fixture)
{
    private const string Betina = "betina.neves";
    private const string Leandro = "leandro.viana";

    private readonly ApoioDoPrazoDaManifestacaoNoEndpoint _processos = new(fixture);
    private readonly ApoioDaManifestacaoDoCandidatoNoEndpoint _candidatos = new(fixture);

    [Fact(DisplayName = "A unidade de outra fase em chamadas não altera o prazo e recebe o 404 da fase não encontrada")]
    public async Task Definir_PelaOutraFase_404()
    {
        (Publicado publicado, Guid matricula) = await PublicarComPrazoNaHabilitacaoAsync();
        DateTimeOffset agora = DateTimeOffset.UtcNow;

        using HttpResponseMessage resposta = await _processos.DefinirAsync(
            Leandro, publicado.Rota(1, matricula), new { inicio = agora.AddDays(-1), fim = agora.AddDays(30) });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
        (await _processos.GravadosAsync(publicado.ProcessoId)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Pela outra fase em chamadas, a chamada não tem prazo")]
    public async Task Consultar_PelaOutraFase_SemPrazo()
    {
        (Publicado publicado, Guid matricula) = await PublicarComPrazoNaHabilitacaoAsync();

        using HttpResponseMessage resposta = await _processos.ConsultarAsync(Leandro, publicado.Rota(1, matricula));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.manifestacao_de_interesse.prazo_nao_encontrado");
    }

    [Fact(DisplayName = "Pela outra fase em chamadas, a lista de confirmações vem vazia; pela fase do prazo, traz a confirmação")]
    public async Task Listar_PelaOutraFase_VemVazia()
    {
        (Publicado publicado, Guid matricula) = await PublicarComPrazoNaHabilitacaoAsync();

        using HttpResponseMessage daMatricula = await _processos.ConsultarAsync(Leandro, publicado.RotaDasManifestacoes(1, matricula));
        using HttpResponseMessage daHabilitacao = await _processos.ConsultarAsync(Betina, publicado.RotaDasManifestacoes(1));

        daMatricula.StatusCode.Should().Be(HttpStatusCode.OK, await daMatricula.Content.ReadAsStringAsync());
        (await daMatricula.Content.ReadAsStringAsync()).Should().Be("[]");
        (await daHabilitacao.Content.ReadAsStringAsync()).Should().NotBe("[]");
    }

    // Betina conduz a habilitação, pelo CEPS, e Leandro a matrícula, pelo CGA; um candidato já confirmou na 1ª chamada.
    private async Task<(Publicado Publicado, Guid Matricula)> PublicarComPrazoNaHabilitacaoAsync()
    {
        (Publicado publicado, Guid matricula) = await _processos.PublicarComDuasFasesEmChamadasAsync();
        await _processos.ConcederAsync(Betina, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.DadosInternosConsultar);
        await _processos.ConcederAsync(Leandro, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DadosInternosConsultar);

        DateTimeOffset agora = DateTimeOffset.UtcNow;
        PrazoDaManifestacaoDeInteresse prazo = await _candidatos.DefinirPrazoAsync(publicado.ProcessoId, agora.AddDays(-1), agora.AddDays(5));
        Candidato candidato = Persona(0);
        await _candidatos.ConfirmarNoBancoAsync(prazo, await _candidatos.InscreverAsync(publicado.ProcessoId, candidato), candidato);
        return (publicado, matricula);
    }
}

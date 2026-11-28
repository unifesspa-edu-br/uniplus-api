namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDaRetificacaoComCiclosNovos;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ProcessoComResultadosPreliminares;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RecusaLida;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// A retificação que muda o que entra em um resultado preliminar já publicado, com o prazo de recurso aberto, pelo endpoint no
/// host real: exige declarar o ciclo novo no pedido, a versão nova guarda o que foi declarado, e cada recusa volta no campo e na
/// ordem do contrato, sem gravar nada.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class CicloNovoNaRetificacaoEndpointTests
{
    private const int DiasDeProrrogacao = 10;

    private readonly CascadingFixture _fixture;

    public CicloNovoNaRetificacaoEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "Prorrogar a fase cujo preliminar já foi publicado, sem declarar o ciclo novo, é recusado com 422 sem campo, cita o tipo de ato pelo nome e não grava nada")]
    public async Task ProrrogacaoSemDeclarar_Retorna422SemCampoESemGravar()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoComOPreliminarDaFaseAsync(nameof(ProrrogacaoSemDeclarar_Retorna422SemCampoESemGravar));
        EstadoGravadoDoProcesso antes = await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId);
        PedidoDaRetificacaoComCiclosNovos pedido = await DaVersaoVigenteAsync(processo, DiasDeProrrogacao);

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        CausaLida causa = (await DeAsync(resposta)).Causas.Should().ContainSingle().Which;
        causa.Codigo.Should().Be(CicloNovoNaoDeclarado);
        causa.Campo.Should().BeNull("faltar declarar não aponta campo do pedido");
        causa.Mensagem.Should().Contain(NomeDoTipoDaFase).And.NotContain(TipoDaFase);
        await resposta.AssertNoPiiAsync();
        (await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId)).Should().BeEquivalentTo(antes, "a recusa não grava versão, ato, divulgação nem período");
    }

    [Fact(DisplayName = "Declarar o ciclo novo da fase é aceito com 204, e a versão nova guarda o ciclo no bloco da retificação")]
    public async Task ProrrogacaoComOCicloDeclarado_AceitaEAVersaoGuardaOCiclo()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoComOPreliminarDaFaseAsync(nameof(ProrrogacaoComOCicloDeclarado_AceitaEAVersaoGuardaOCiclo));
        PedidoDaRetificacaoComCiclosNovos pedido = (await DaVersaoVigenteAsync(processo, DiasDeProrrogacao)).Declarando(PreliminarDaFase());

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await ConferirCiclosGuardadosAsync(processo, processo.Itens.PreliminarDaFase);
    }

    [Fact(DisplayName = "Declarar o ciclo novo de um preliminar aberto que a retificação não exigia é aceito e guardado")]
    public async Task DeclaracaoAcimaDoMinimo_EAceitaEGuardada()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoComOPreliminarDaFaseAsync(nameof(DeclaracaoAcimaDoMinimo_EAceitaEGuardada));
        PedidoDaRetificacaoComCiclosNovos pedido = (await DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0)).Declarando(PreliminarDaFase());

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await ConferirCiclosGuardadosAsync(processo, processo.Itens.PreliminarDaFase);
    }

    [Fact(DisplayName = "Declarar o ciclo novo de uma etapa cujo preliminar não saiu é recusado com 422 em ciclosNovos[0], cita o tipo de ato e não grava nada")]
    public async Task CicloDeEtapaSemPreliminarPublicado_Retorna422NoItemDoPedido()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, nameof(CicloDeEtapaSemPreliminarPublicado_Retorna422NoItemDoPedido));
        EstadoGravadoDoProcesso antes = await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId);
        PedidoDaRetificacaoComCiclosNovos pedido = (await DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0)).Declarando(PreliminarDaEtapa());

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        CausaLida causa = (await DeAsync(resposta)).Causas.Should().ContainSingle().Which;
        causa.Codigo.Should().Be(CicloNovoSemPreliminarAberto);
        causa.Campo.Should().Be("ciclosNovos[0]");
        causa.Mensagem.Should().Contain(NomeDoTipoDaEtapa).And.NotContain(TipoDaEtapa);
        (await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId)).Should().BeEquivalentTo(antes);
    }

    [Fact(DisplayName = "As recusas do ciclo novo voltam juntas com a de antecipar o término da fase, na ordem prazos, ciclo não declarado e item sem preliminar aberto")]
    public async Task RecusasDoCicloNovo_VoltamJuntasComAAntecipacao_NaOrdemDoContrato()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoComOPreliminarDaFaseAsync(nameof(RecusasDoCicloNovo_VoltamJuntasComAAntecipacao_NaOrdemDoContrato));
        EstadoGravadoDoProcesso antes = await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId);
        PedidoDaRetificacaoComCiclosNovos pedido = (await DaVersaoVigenteAsync(processo, diasNoFimDaFase: -1)).Declarando(DefinitivoDaFase(), PreliminarDaEtapa());

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        ConferirOrdemDasRecusas(await DeAsync(resposta));
        await resposta.AssertNoPiiAsync();
        (await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId)).Should().BeEquivalentTo(antes);
    }

    [Fact(DisplayName = "O item declarado como definitivo e o que não existe na versão publicada são recusados em ciclosNovos[i], na ordem do pedido")]
    public async Task ItemDefinitivoEItemInexistente_SaemNoGrupoDosDeclaradosSemPreliminarAberto()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, nameof(ItemDefinitivoEItemInexistente_SaemNoGrupoDosDeclaradosSemPreliminarAberto));
        PedidoDaRetificacaoComCiclosNovos pedido = (await DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0))
            .Declarando(Ciclo("fase_que_nao_existe", null, TipoDaFase, Preliminar), DefinitivoDaFase());

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        (await DeAsync(resposta)).Causas.Select(static causa => (causa.Codigo, causa.Campo)).Should().Equal(
            (CicloNovoSemPreliminarAberto, "ciclosNovos[0]"), (CicloNovoSemPreliminarAberto, "ciclosNovos[1]"));
    }

    private static void ConferirOrdemDasRecusas(RecusaLida recusa)
    {
        recusa.Causas.Select(static causa => (causa.Codigo, causa.Campo))
            .Should().Equal(
                (TerminoDaInscricaoAntecipado, "/cronograma/fases/0/fim"),
                (CicloNovoNaoDeclarado, null),
                (CicloNovoSemPreliminarAberto, "ciclosNovos[0]"),
                (CicloNovoSemPreliminarAberto, "ciclosNovos[1]"));
        recusa.Causas.Single(static causa => causa.Codigo == CicloNovoNaoDeclarado).Mensagem.Should().Contain(NomeDoTipoDaFase);
    }

    private async Task<ProcessoComResultadosPreliminares> PublicadoComOPreliminarDaFaseAsync(string nome)
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, nome);
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);

        return processo;
    }

    private async Task ConferirCiclosGuardadosAsync(ProcessoComResultadosPreliminares processo, params Guid[] itens)
    {
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(_fixture, processo.ProcessoId);
        versoes.Should().HaveCount(2);
        EnvelopeReidratado envelope = ApoioDoEnvelopeCodec.Reidratado(versoes[1]);
        IdentidadeDoItemDoEdital[] esperados = [.. await Task.WhenAll(itens.Select(processo.IdentidadeAsync))];

        envelope.Retificacao!.CiclosNovos.Should().BeEquivalentTo(esperados);
        ApoioDoEnvelopeCodec.Reidratado(versoes[0]).Retificacao.Should().BeNull("a primeira publicação não tem o bloco da retificação");
    }
}

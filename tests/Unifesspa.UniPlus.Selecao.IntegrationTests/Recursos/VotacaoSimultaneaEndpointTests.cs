namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

/// <summary>
/// Atos da banca que chegam juntos esperam pela trava do processo e são gravados um depois do outro. Cada teste segura a trava até
/// que todos os pedidos estejam esperando por ela.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class VotacaoSimultaneaEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "De dois votos iguais do mesmo lugar ao mesmo tempo, um é gravado e o outro recebe a recusa do voto repetido")]
    public async Task DoisVotosDoMesmoLugar()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();

        (HttpStatusCode Status, string Corpo)[] respostas = await JuntosAsync(cenario,
            () => cenario.VotarAsync(cenario.Integrante, proposta, "FAVORAVEL"),
            () => cenario.VotarAsync(cenario.Integrante, proposta, "FAVORAVEL"));

        respostas.Should().ContainSingle(static resposta => resposta.Status == HttpStatusCode.Created);
        respostas.Should().ContainSingle(static resposta => resposta.Status == HttpStatusCode.Conflict)
            .Which.Corpo.Should().Contain(VotacaoDaBancaErrorCodes.VotoRepetido);
        (await cenario.PropostaGravadaAsync()).Votos.Should().ContainSingle();
    }

    [Fact(DisplayName = "O voto que chega junto com o encerramento entra na contagem ou é recusado, e nunca fica fora dela em silêncio")]
    public async Task VotoEEncerramentoJuntos()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();
        await LerAsync(cenario.VotarAsync(cenario.Presidencia, proposta, "FAVORAVEL"), HttpStatusCode.Created);
        await LerAsync(cenario.VotarAsync(cenario.Integrante, proposta, "FAVORAVEL"), HttpStatusCode.Created);

        (HttpStatusCode Status, string Corpo)[] respostas = await JuntosAsync(cenario,
            () => cenario.VotarAsync(cenario.Vice, proposta, "DESFAVORAVEL"),
            () => cenario.EncerrarAsync(cenario.Presidencia, proposta));

        respostas[1].Status.Should().Be(HttpStatusCode.Created, respostas[1].Corpo);
        await ExigirVotoContadoOuRecusadoAsync(cenario, respostas[0]);
    }

    private static async Task ExigirVotoContadoOuRecusadoAsync(CenarioDaVotacaoPelaApi cenario, (HttpStatusCode Status, string Corpo) voto)
    {
        PropostaDoJulgamento gravada = await cenario.PropostaGravadaAsync();
        bool votou = voto.Status == HttpStatusCode.Created;
        voto.Corpo.Should().Contain(votou ? "votacaoEncerrada" : JulgamentoDeRecursoErrorCodes.VotacaoEncerrada);
        gravada.Votos.Should().HaveCount(votou ? 3 : 2);
        (gravada.Votacao!.Favoraveis, gravada.Votacao.Desfavoraveis).Should().Be((2, votou ? 1 : 0));
    }

    [Fact(DisplayName = "Os dois últimos votos ao mesmo tempo são contados, e o que é gravado por último encerra a votação")]
    public async Task DoisUltimosVotosJuntos_EncerramAVotacao()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, BancasDeTeste.RegraComVotoDeTodos());
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Presidencia);
        await LerAsync(cenario.VotarAsync(cenario.Presidencia, proposta, "FAVORAVEL"), HttpStatusCode.Created);

        (HttpStatusCode Status, string Corpo)[] respostas = await JuntosAsync(cenario,
            () => cenario.VotarAsync(cenario.Vice, proposta, "FAVORAVEL"),
            () => cenario.VotarAsync(cenario.Integrante, proposta, "DESFAVORAVEL"));

        respostas.Should().AllSatisfy(static resposta => resposta.Status.Should().Be(HttpStatusCode.Created, resposta.Corpo));
        respostas.Should().ContainSingle(static resposta => resposta.Corpo.Contains("\"votacaoEncerrada\":true", StringComparison.Ordinal));
        PropostaDoJulgamento gravada = await cenario.PropostaGravadaAsync();
        gravada.Votos.Should().HaveCount(3);
        (gravada.Votacao!.Favoraveis, gravada.Votacao.Desfavoraveis, gravada.Votacao.EncerradaPorContaId).Should().Be((2, 1, null));
    }

    [Fact(DisplayName = "Quem é substituído enquanto o voto espera pela trava não vota: a designação é conferida de novo")]
    public async Task SubstituidoDuranteAEspera()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await using SessaoQueRetemProcessoOuRascunho trava = await SessaoQueRetemProcessoOuRascunho.AbrirAsync(fixture.ConnectionString, cenario.Processo.ProcessoId);
        Task<HttpResponseMessage> voto = cenario.VotarAsync(cenario.Integrante, proposta, "FAVORAVEL");
        await trava.AguardarOperacaoEsperandoAsync();

        await cenario.SubstituirOIntegranteAsync(suplente);
        await trava.LiberarAsync();

        await ExigirRecusaAsync(voto, HttpStatusCode.Conflict, AtoDaBancaErrorCodes.DesignacaoMudou);
        (await cenario.PropostaGravadaAsync()).Votos.Should().BeEmpty();
    }

    [Fact(DisplayName = "De duas decisões ao mesmo tempo, uma é gravada e a outra recebe que o julgamento já tem decisão")]
    public async Task DuasDecisoesJuntas()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, materia: TipoMotivoDeDecisao.AnaliseDocumental);
        Guid proposta = await cenario.ProporEAprovarAsync();
        Guid motivo = await cenario.EscolherMotivoAsync();

        (HttpStatusCode Status, string Corpo)[] respostas = await JuntosAsync(cenario,
            () => cenario.DecidirAsync(cenario.Presidencia, proposta, motivo),
            () => cenario.DecidirAsync(cenario.Vice, proposta, motivo));

        respostas.Should().ContainSingle(static resposta => resposta.Status == HttpStatusCode.Created);
        respostas.Should().ContainSingle(static resposta => resposta.Status == HttpStatusCode.Conflict)
            .Which.Corpo.Should().Contain(JulgamentoDeRecursoErrorCodes.JulgamentoConcluido);
    }

    [Fact(DisplayName = "Onde uma só pessoa decide, de duas decisões ao mesmo tempo uma é gravada e a outra recebe que o julgamento já tem decisão")]
    public async Task DuasDecisoesDeUmaSoPessoaJuntas()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarComUmaSoPessoaAsync();
        await LerAsync(cenario.AssumirAsync(cenario.Integrante), HttpStatusCode.Created);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Integrante);
        Guid motivo = await cenario.EscolherMotivoAsync();

        (HttpStatusCode Status, string Corpo)[] respostas = await JuntosAsync(cenario,
            () => cenario.DecidirAsync(cenario.Integrante, proposta, motivo),
            () => cenario.DecidirAsync(cenario.Integrante, proposta, motivo));

        respostas.Should().ContainSingle(static resposta => resposta.Status == HttpStatusCode.Created);
        respostas.Should().ContainSingle(static resposta => resposta.Status == HttpStatusCode.Conflict)
            .Which.Corpo.Should().Contain(JulgamentoDeRecursoErrorCodes.JulgamentoConcluido);
    }

    [Fact(DisplayName = "De duas pessoas que assumem o mesmo recurso ao mesmo tempo, uma fica com ele e a outra recebe que ele já está atribuído")]
    public async Task DuasAssuncoesJuntas()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarComUmaSoPessoaAsync();

        (HttpStatusCode Status, string Corpo)[] respostas = await JuntosAsync(cenario,
            () => cenario.AssumirAsync(cenario.Integrante),
            () => cenario.AssumirAsync(cenario.Vice));

        respostas.Should().ContainSingle(static resposta => resposta.Status == HttpStatusCode.Created);
        respostas.Should().ContainSingle(static resposta => resposta.Status == HttpStatusCode.Conflict)
            .Which.Corpo.Should().Contain(JulgamentoDeRecursoErrorCodes.JaAtribuido);
        (await cenario.JulgamentoGravadoAsync()).Atribuicoes.Should().ContainSingle();
    }

    [Fact]
    public async Task Assumir_IntegranteSubstituido_GravaAtribuicaoDoSuplente()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarComUmaSoPessoaAsync();
        await LerAsync(cenario.AssumirAsync(cenario.Integrante), HttpStatusCode.Created);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await cenario.SubstituirOIntegranteAsync(suplente);

        await LerAsync(cenario.AssumirAsync(suplente), HttpStatusCode.Created);

        IReadOnlyList<AtribuicaoDoJulgamento> atribuicoes = (await cenario.JulgamentoGravadoAsync()).Atribuicoes;
        atribuicoes.Should().HaveCount(2);
        AtribuicaoDoJulgamento sucessora = atribuicoes.Single(a => a.DesignacaoId == suplente.Id);
        sucessora.AtribuicaoAnteriorId.Should().Be(atribuicoes.Single(a => a.DesignacaoId == cenario.Integrante.Id).Id);
        sucessora.AssumidaPorSubstituicao.Should().BeTrue();
        sucessora.Justificativa.Should().BeNull();
    }

    [Fact(DisplayName = "De duas passagens do recurso feitas sobre a mesma atribuição, uma é gravada e a outra recebe que a atribuição mudou")]
    public async Task DuasPassagensJuntas()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarComUmaSoPessoaAsync();
        Guid primeira = await PassarAoIntegranteAsync(cenario);

        (HttpStatusCode Status, string Corpo)[] respostas = await JuntosAsync(cenario,
            () => cenario.AtribuirAsync(cenario.Presidencia, cenario.Vice.Id, primeira),
            () => cenario.AtribuirAsync(cenario.Vice, cenario.Presidencia.Id, primeira));

        ExigirSoUmAceito(respostas, JulgamentoDeRecursoErrorCodes.AtribuicaoMudou, JulgamentoDeRecursoErrorCodes.AtribuicaoMudou);
        IReadOnlyList<AtribuicaoDoJulgamento> gravadas = (await cenario.JulgamentoGravadoAsync()).Atribuicoes;
        gravadas.Should().HaveCount(2);
        gravadas.Should().ContainSingle(atribuicao => atribuicao.AtribuicaoAnteriorId == primeira);
    }

    [Fact(DisplayName = "Da decisão e da passagem do recurso pedidas ao mesmo tempo, só uma é aceita")]
    public async Task DecisaoEPassagemJuntas()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarComUmaSoPessoaAsync();
        Guid primeira = await PassarAoIntegranteAsync(cenario);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Integrante);
        Guid motivo = await cenario.EscolherMotivoAsync();

        (HttpStatusCode Status, string Corpo)[] respostas = await JuntosAsync(cenario,
            () => cenario.DecidirAsync(cenario.Integrante, proposta, motivo),
            () => cenario.AtribuirAsync(cenario.Presidencia, cenario.Vice.Id, primeira));

        await ExigirSoADecisaoOuAPassagemAsync(cenario, respostas);
    }

    private static async Task ExigirSoADecisaoOuAPassagemAsync(
        CenarioDaVotacaoPelaApi cenario, (HttpStatusCode Status, string Corpo)[] respostas)
    {
        bool decidiu = ExigirSoUmAceito(
            respostas, JulgamentoDeRecursoErrorCodes.NaoEstaComVoce, JulgamentoDeRecursoErrorCodes.JulgamentoConcluido);
        JulgamentoDeRecurso gravado = await cenario.JulgamentoGravadoAsync();
        (gravado.Decisao is not null, gravado.AtribuicaoVigente!.DesignacaoId)
            .Should().Be((decidiu, decidiu ? cenario.Integrante.Id : cenario.Vice.Id));
    }

    [Fact(DisplayName = "Entre assumir e passar o recurso livre ao mesmo tempo, só um pedido é aceito, e o outro recebe a própria recusa")]
    public async Task AssuncaoEPassagemJuntas()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarComUmaSoPessoaAsync();

        (HttpStatusCode Status, string Corpo)[] respostas = await JuntosAsync(cenario,
            () => cenario.AssumirAsync(cenario.Integrante),
            () => cenario.AtribuirAsync(cenario.Presidencia, cenario.Vice.Id));

        bool assumiu = ExigirSoUmAceito(
            respostas, JulgamentoDeRecursoErrorCodes.JaAtribuido, JulgamentoDeRecursoErrorCodes.AtribuicaoMudou);
        (await cenario.JulgamentoGravadoAsync()).Atribuicoes.Should().ContainSingle()
            .Which.DesignacaoId.Should().Be(assumiu ? cenario.Integrante.Id : cenario.Vice.Id);
    }

    [Fact(DisplayName = "A decisão pedida enquanto a classificação é calculada espera o cálculo terminar para ser gravada")]
    public async Task DecisaoDuranteOCalculo_Espera()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, materia: TipoMotivoDeDecisao.AnaliseDocumental);
        Guid proposta = await cenario.ProporEAprovarAsync();
        Guid motivo = await cenario.EscolherMotivoAsync();
        await using SessaoQueRetemProcessoOuRascunho calculo = await SessaoQueRetemProcessoOuRascunho.AbrirCompartilhadaAsync(
            fixture.ConnectionString, cenario.Processo.ProcessoId);
        Task<HttpResponseMessage> decisao = cenario.DecidirAsync(cenario.Presidencia, proposta, motivo);

        await calculo.AguardarOperacaoEsperandoAsync();
        (await cenario.JulgamentoGravadoAsync()).Decisao.Should().BeNull();
        await calculo.LiberarAsync();

        await LerAsync(decisao, HttpStatusCode.Created);
        (await cenario.JulgamentoGravadoAsync()).Decisao.Should().NotBeNull();
    }

    [Fact(DisplayName = "A proposta registrada junto com um voto substitui a votada, e o voto é dado antes dela ou recusado")]
    public async Task PropostaEVotoJuntos()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Presidencia);

        (HttpStatusCode Status, string Corpo)[] respostas = await JuntosAsync(cenario,
            () => cenario.VotarAsync(cenario.Integrante, proposta, "FAVORAVEL"),
            () => cenario.RegistrarPropostaAsync(cenario.Presidencia));

        respostas[1].Status.Should().Be(HttpStatusCode.Created, respostas[1].Corpo);
        bool votou = respostas[0].Status == HttpStatusCode.Created;
        respostas[0].Corpo.Should().Contain(votou ? "votacaoEncerrada" : JulgamentoDeRecursoErrorCodes.PropostaMudou);
        PropostaDoJulgamento atual = await cenario.PropostaGravadaAsync();
        (atual.Numero, atual.Votos.Count).Should().Be((2, 0));
    }

    [Fact(DisplayName = "Duas propostas ao mesmo tempo são gravadas uma depois da outra, cada uma com o próprio número")]
    public async Task DuasPropostasJuntas()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);

        (HttpStatusCode Status, string Corpo)[] respostas = await JuntosAsync(cenario,
            () => cenario.RegistrarPropostaAsync(cenario.Presidencia),
            () => cenario.RegistrarPropostaAsync(cenario.Vice));

        respostas.Should().AllSatisfy(static resposta => resposta.Status.Should().Be(HttpStatusCode.Created, resposta.Corpo));
        (await cenario.JulgamentoGravadoAsync()).Propostas.Select(static gravada => gravada.Numero).Should().BeEquivalentTo([1, 2]);
    }

    private Task<CenarioDaVotacaoPelaApi> CriarComUmaSoPessoaAsync() => CriarAsync(
        fixture, DecisaoPorUmaSoPessoaEndpointTests.UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental,
        "ESCOLHA_DO_AVALIADOR");

    private static async Task<Guid> PassarAoIntegranteAsync(CenarioDaVotacaoPelaApi cenario) =>
        (await LerAsync(cenario.AtribuirAsync(cenario.Presidencia, cenario.Integrante.Id), HttpStatusCode.Created))
            .GetProperty("atribuicaoId").GetGuid();

    /// <summary>
    /// Confere que só um dos dois pedidos é aceito e que o outro recebe a recusa dele, e diz se o aceito é o primeiro. A ordem em
    /// que o banco os atende não é fixa.
    /// </summary>
    private static bool ExigirSoUmAceito(
        (HttpStatusCode Status, string Corpo)[] respostas, string recusaDoPrimeiro, string recusaDoSegundo)
    {
        bool aceitouOPrimeiro = respostas[0].Status == HttpStatusCode.Created;
        (HttpStatusCode Status, string Corpo) aceito = respostas[aceitouOPrimeiro ? 0 : 1];
        (HttpStatusCode Status, string Corpo) recusado = respostas[aceitouOPrimeiro ? 1 : 0];

        aceito.Status.Should().Be(HttpStatusCode.Created, aceito.Corpo);
        recusado.Status.Should().Be(HttpStatusCode.Conflict, recusado.Corpo);
        recusado.Corpo.Should().Contain(aceitouOPrimeiro ? recusaDoSegundo : recusaDoPrimeiro);
        return aceitouOPrimeiro;
    }

    /// <summary>Envia os pedidos com o processo travado e solta a trava quando todos esperam por ela. As respostas vêm na ordem dos pedidos.</summary>
    private async Task<(HttpStatusCode Status, string Corpo)[]> JuntosAsync(CenarioDaVotacaoPelaApi cenario, params Func<Task<HttpResponseMessage>>[] pedidos)
    {
        await using SessaoQueRetemProcessoOuRascunho trava = await SessaoQueRetemProcessoOuRascunho.AbrirAsync(fixture.ConnectionString, cenario.Processo.ProcessoId);
        Task<(HttpStatusCode, string)>[] envios = [.. pedidos.Select(static enviar => LerRespostaAsync(enviar()))];
        await trava.AguardarOperacoesEsperandoAsync(envios.Length);
        await trava.LiberarAsync();
        return await Task.WhenAll(envios);
    }

    private static async Task<(HttpStatusCode Status, string Corpo)> LerRespostaAsync(Task<HttpResponseMessage> envio)
    {
        using HttpResponseMessage resposta = await envio;
        return (resposta.StatusCode, await resposta.Content.ReadAsStringAsync());
    }
}

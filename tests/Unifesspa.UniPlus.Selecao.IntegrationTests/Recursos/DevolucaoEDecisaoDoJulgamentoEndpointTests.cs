namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

/// <summary>A banca devolve a proposta e decide o recurso pela API inteira, com permissão, designação, cifra e banco.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DevolucaoEDecisaoDoJulgamentoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "O vice devolve a proposta, a justificativa fica cifrada e o julgamento volta a ficar sem proposta")]
    public async Task Devolver()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();

        using HttpResponseMessage resposta = await cenario.DevolverAsync(cenario.Vice, proposta);
        string corpo = await resposta.Content.ReadAsStringAsync();

        (resposta.StatusCode, resposta.Headers.CacheControl!.NoStore).Should().Be((HttpStatusCode.Created, true), corpo);
        resposta.Headers.Location.Should().NotBeNull();
        corpo.Should().NotContain(Justificativa);
        await ExigirDevolucaoDoViceCifradaAsync(cenario);
        JsonElement consulta = await LerAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.OK);
        consulta.GetProperty("proposta").ValueKind.Should().Be(JsonValueKind.Null);
        ExigirADevolucaoSemAutor(consulta.GetProperty("ultimaDevolucao"));
    }

    private static void ExigirADevolucaoSemAutor(JsonElement devolucao)
    {
        devolucao.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo("justificativa", "devolvidaEm");
        devolucao.GetProperty("justificativa").GetString().Should().Be(Justificativa);
    }

    [Fact(DisplayName = "Decidir com um motivo da consulta grava a decisão cifrando a justificativa; a mesma chave repete a resposta e outra é recusada")]
    public async Task Decidir()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, materia: TipoMotivoDeDecisao.AnaliseDocumental);
        Guid proposta = await cenario.ProporEAprovarAsync();
        Guid motivo = await cenario.EscolherMotivoAsync();
        await ExigirSoOMotivoEscolhidoAceitoAsync(cenario, motivo);
        string chave = Guid.NewGuid().ToString();

        JsonElement primeira = await LerAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo, chave: chave), HttpStatusCode.Created);
        JsonElement repetida = await LerAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo, chave: chave), HttpStatusCode.Created);
        await ExigirRecusaAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo),
            HttpStatusCode.Conflict, JulgamentoDeRecursoErrorCodes.JulgamentoConcluido);

        await ExigirUmaSoDecisaoFavoravelAsync(cenario, motivo, primeira, repetida);
        await ExigirNaConsultaDecididoAsync(cenario, motivo);
    }

    private static async Task ExigirNaConsultaDecididoAsync(CenarioDaVotacaoPelaApi cenario, Guid motivo)
    {
        JsonElement consulta = await LerAsync(cenario.ConsultarAsync(cenario.Presidencia), HttpStatusCode.OK);
        consulta.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("DECIDIDO");
        JsonElement decisao = consulta.GetProperty("decisaoDoRecurso");
        decisao.EnumerateObject().Select(static campo => campo.Name).Should()
            .BeEquivalentTo("sentido", "motivo", "justificativa", "decididaEm");
        decisao.GetProperty("motivo").GetProperty("id").GetGuid().Should().Be(motivo);
        decisao.GetProperty("justificativa").GetString().Should().Be(Justificativa);
    }

    private static async Task ExigirDevolucaoDoViceCifradaAsync(CenarioDaVotacaoPelaApi cenario)
    {
        DevolucaoDaProposta devolucao = (await cenario.JulgamentoGravadoAsync()).Propostas.Should().ContainSingle().Subject.Devolucao!;
        devolucao.DevolvidaPorContaId.Should().Be(cenario.Vice.Pessoa.ContaId);
        devolucao.Justificativa.ParaBytes().Should().NotEqual(Encoding.UTF8.GetBytes(Justificativa));
        (await cenario.DecifrarAsync(devolucao.Justificativa)).Should().Be(Justificativa);
    }

    private static async Task ExigirSoOMotivoEscolhidoAceitoAsync(CenarioDaVotacaoPelaApi cenario, Guid motivo)
    {
        JsonElement consulta = await LerAsync(cenario.ConsultarAsync(cenario.Presidencia), HttpStatusCode.OK);
        consulta.GetProperty("motivosAceitos").EnumerateArray().Select(static aceito => aceito.GetProperty("id").GetGuid()).Should().Equal(motivo);
    }

    private static async Task ExigirUmaSoDecisaoFavoravelAsync(CenarioDaVotacaoPelaApi cenario, Guid motivo, JsonElement primeira, JsonElement repetida)
    {
        DecisaoDeRecurso decisao = (await cenario.JulgamentoGravadoAsync()).Decisao!;
        repetida.GetProperty("id").GetGuid().Should().Be(primeira.GetProperty("id").GetGuid()).And.Be(decisao.Id);
        (decisao.Sentido, decisao.MotivoId, decisao.DecididaPorContaId)
            .Should().Be((SentidoDoMotivo.Favoravel, motivo, cenario.Presidencia.Pessoa.ContaId));
        (await cenario.DecifrarAsync(decisao.Justificativa)).Should().Be(Justificativa);
    }

    [Theory(DisplayName = "A decisão desfavorável devolve na consulta os itens do edital citados e, sem eles, não traz o campo")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DecidirDesfavoravel_ComESemItens(bool comItens)
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();
        await cenario.VotarEEncerrarAsync(proposta, "DESFAVORAVEL");
        Guid motivo = await cenario.EscolherMotivoAsync(SentidoDoMotivo.Desfavoravel);
        string[]? itens = comItens ? ["9.2.1", "3.8"] : null;

        await LerAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo, itensDoEdital: itens), HttpStatusCode.Created);

        await ExigirOsItensNaConsultaAsync(cenario, itens);
    }

    private static async Task ExigirOsItensNaConsultaAsync(CenarioDaVotacaoPelaApi cenario, string[]? itens)
    {
        JsonElement decisao = (await LerAsync(cenario.ConsultarAsync(cenario.Presidencia), HttpStatusCode.OK))
            .GetProperty("decisaoDoRecurso");

        decisao.TryGetProperty("itensDoEdital", out JsonElement gravados).Should().Be(itens is not null);
        if (itens is not null) { gravados.EnumerateArray().Select(static item => item.GetString()).Should().Equal(itens); }
    }

    [Fact(DisplayName = "A decisão favorável com itens do edital é recusada, sem repetir o item, e nada se grava")]
    public async Task DecidirFavoravelComItens_Recusada()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, materia: TipoMotivoDeDecisao.AnaliseDocumental);
        Guid proposta = await cenario.ProporEAprovarAsync();
        Guid motivo = await cenario.EscolherMotivoAsync();

        JsonElement recusa = await LerAsync(
            cenario.DecidirAsync(cenario.Presidencia, proposta, motivo, itensDoEdital: ["item fictício"]), HttpStatusCode.UnprocessableEntity);

        recusa.GetProperty("code").GetString().Should().Be("uniplus.selecao.parecer_da_banca.itens_do_edital_nao_admitidos");
        recusa.GetRawText().Should().NotContain("item fictício");
        (await cenario.JulgamentoGravadoAsync()).Decisao.Should().BeNull();
    }

    [Fact(DisplayName = "A proposta aprovada que não melhora o resultado não se defere, nada se grava, e devolvida ela outra se registra")]
    public async Task FavoravelSemMelhora()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Presidencia);
        await cenario.AprovarAsync(proposta);
        Guid motivo = await cenario.EscolherMotivoAsync();

        JsonElement recusa = await LerAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo), HttpStatusCode.UnprocessableEntity);

        recusa.GetProperty("code").GetString().Should().Be(JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora);
        recusa.GetProperty("detail").GetString().Should().Be(JulgamentoDeRecursoErrors.DeferimentoSemMelhora().Message);
        await ExigirSoAVotacaoAsync(cenario, proposta);
        await ExigirOutraPropostaDepoisDaDevolucaoAsync(cenario, proposta);
    }

    private static async Task ExigirSoAVotacaoAsync(CenarioDaVotacaoPelaApi cenario, Guid proposta)
    {
        JulgamentoDeRecurso gravado = await cenario.JulgamentoGravadoAsync();
        PropostaDoJulgamento atual = gravado.PropostaAtual!;
        gravado.Decisao.Should().BeNull();
        (atual.Id, atual.Votos.Count, atual.Votacao is not null).Should().Be((proposta, 2, true));
    }

    private static async Task ExigirOutraPropostaDepoisDaDevolucaoAsync(CenarioDaVotacaoPelaApi cenario, Guid devolvida)
    {
        await LerAsync(cenario.DevolverAsync(cenario.Presidencia, devolvida), HttpStatusCode.Created);
        Guid outra = await cenario.PropostaRegistradaAsync(cenario.Presidencia);
        PropostaDoJulgamento nova = await cenario.PropostaGravadaAsync();
        (nova.Id, nova.Numero).Should().Be((outra, 2));
    }

    [Fact(DisplayName = "As recusas independentes da decisão e da devolução saem todas na mesma resposta")]
    public async Task RecusasJuntas()
    {
        await using CenarioDaVotacaoPelaApi cenario = await SoComAPresidenciaAsync(fixture, DateTimeOffset.UtcNow.AddDays(1));

        JsonElement devolucao = await LerAsync(
            cenario.DevolverAsync(cenario.Presidencia, Guid.CreateVersion7(), "  "), HttpStatusCode.UnprocessableEntity);
        Guid proposta = await cenario.ProporAsync();
        JsonElement decisao = await LerAsync(
            cenario.DecidirAsync(cenario.Presidencia, proposta, Guid.CreateVersion7(), justificativa: null), HttpStatusCode.UnprocessableEntity);

        Codigos(devolucao).Should().Equal(JulgamentoDeRecursoErrorCodes.PrazoEmCurso, JulgamentoDeRecursoErrorCodes.VotoSemProposta,
            JulgamentoDeRecursoErrorCodes.JustificativaInvalida);
        Codigos(decisao).Should().Equal(JulgamentoDeRecursoErrorCodes.PrazoEmCurso, JulgamentoDeRecursoErrorCodes.VotacaoEmCurso,
            JulgamentoDeRecursoErrorCodes.MotivoNaoAceito, JulgamentoDeRecursoErrorCodes.JustificativaInvalida);
    }

    [Fact(DisplayName = "O integrante que não conduz não devolve nem decide, mesmo com a permissão")]
    public async Task Integrante_NaoDevolveNemDecide()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();

        await LerAsync(cenario.DevolverAsync(cenario.Integrante, proposta), HttpStatusCode.NotFound);
        await LerAsync(cenario.DecidirAsync(cenario.Integrante, proposta, Guid.CreateVersion7()), HttpStatusCode.NotFound);

        (await cenario.PropostaGravadaAsync()).Devolucao.Should().BeNull();
    }

    [Fact(DisplayName = "Quem está inscrito no processo é impedido de devolver e de decidir, mesmo na presidência")]
    public async Task Inscrita_Impedida()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();
        await cenario.Processo.InscreverAsync(cenario.Presidencia.Pessoa);
        const string impedida = "uniplus.auth.impedido_por_inscricao_no_processo";

        await ExigirRecusaAsync(cenario.DevolverAsync(cenario.Presidencia, proposta), HttpStatusCode.Forbidden, impedida);
        await ExigirRecusaAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, Guid.CreateVersion7()), HttpStatusCode.Forbidden, impedida);

        (await cenario.PropostaGravadaAsync()).Devolucao.Should().BeNull();
    }
}

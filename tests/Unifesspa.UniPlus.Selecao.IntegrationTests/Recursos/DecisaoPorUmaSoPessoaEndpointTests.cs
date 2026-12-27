namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

/// <summary>
/// O julgamento na banca que decide por ato individual, pela API: o titular em exercício assume o recurso ou o recebe de quem
/// conduz a banca, propõe e decide com a permissão de julgar, sem voto nem encerramento, e a decisão se grava sem votação.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DecisaoPorUmaSoPessoaEndpointTests(CascadingFixture fixture)
{
    internal static RegraDeDeliberacao UmaSoPessoaDecide() => RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
        ModoDeDeliberacao.AtoIndividual.Codigo(), Integrantes: 3, Suplentes: 0, new(null, null, null, null, null),
        TemVicePresidente: true)).Value!;

    private static RegraDeDeliberacao UmaSoPessoaDecideComFaixa() => RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
        ModoDeDeliberacao.AtoIndividual.Codigo(), Integrantes: null, Suplentes: 1, new(null, null, null, null, null), new(2, 3),
        TemVicePresidente: true)).Value!;

    private const string Escolha = "ESCOLHA_DO_AVALIADOR";

    [Fact(DisplayName = "O titular comum, sem a permissão de presidir, assume, propõe e decide, e a decisão é gravada sem votação")]
    public async Task TitularComum_ProponeEDecide()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental, Escolha);
        DesignacaoNaBanca titular = await cenario.DesignarSoParaJulgarAsync();
        await ExigirRecusaAsync(cenario.RegistrarPropostaAsync(titular), HttpStatusCode.Conflict, JulgamentoDeRecursoErrorCodes.NaoEstaComVoce);
        await LerAsync(cenario.AssumirAsync(titular), HttpStatusCode.Created);
        Guid proposta = await cenario.PropostaRegistradaAsync(titular);
        Guid motivo = await cenario.EscolherMotivoAsync(SentidoDoMotivo.Desfavoravel);

        ExigirConsultaDeUmaSoPessoa(await LerAsync(cenario.ConsultarAsync(titular), HttpStatusCode.OK));
        await LerAsync(cenario.DecidirAsync(titular, proposta, motivo), HttpStatusCode.Created);

        DecisaoDeRecurso decisao = (await cenario.JulgamentoGravadoAsync()).Decisao!;
        (decisao.VotacaoId, decisao.PropostaId, decisao.Sentido, decisao.DecididaPorContaId)
            .Should().Be((null, proposta, SentidoDoMotivo.Desfavoravel, titular.Pessoa.ContaId));
        (await cenario.DecifrarAsync(decisao.Justificativa)).Should().Be(Justificativa);
    }

    [Fact(DisplayName = "Na lista, quem assumiu o recurso o vê com ele, e a presidência o vê com outra pessoa")]
    public async Task Lista_ComQuemEstaORecurso()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental, Escolha);
        DesignacaoNaBanca titular = await cenario.DesignarSoParaJulgarAsync();

        await LerAsync(cenario.AssumirAsync(titular), HttpStatusCode.Created);

        await ExigirNaListaAsync(cenario, titular, "COM_VOCE");
        await ExigirNaListaAsync(cenario, cenario.Presidencia, "COM_OUTRA_PESSOA");
    }

    private static async Task ExigirNaListaAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca quem, string situacao)
    {
        JsonElement item = (await LerAsync(cenario.ListarAsync(quem), HttpStatusCode.OK)).EnumerateArray().Should().ContainSingle().Subject;
        (item.GetProperty("decididoPorUmaPessoa").GetBoolean(),
            item.GetProperty("atribuicao").GetProperty("situacao").GetProperty("codigo").GetString()).Should().Be((true, situacao));
    }

    [Fact(DisplayName = "O suplente não propõe nem decide enquanto não substitui um titular")]
    public async Task Suplente_SoDecideEmSubstituicao()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental, Escolha);
        DesignacaoNaBanca suplente = await cenario.DesignarSoParaJulgarAsync(TitularidadeNaBanca.Suplente);
        Guid motivo = await cenario.EscolherMotivoAsync();
        await LerAsync(cenario.RegistrarPropostaAsync(suplente), HttpStatusCode.NotFound);

        await cenario.SubstituirOIntegranteAsync(suplente);

        await LerAsync(cenario.AssumirAsync(suplente), HttpStatusCode.Created);
        Guid proposta = await cenario.PropostaRegistradaAsync(suplente);
        await LerAsync(cenario.DecidirAsync(suplente, proposta, motivo), HttpStatusCode.Created);
    }

    [Theory(DisplayName = "Votar e encerrar são recusados porque não há votação, também na banca com faixa de integrantes")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VotarEEncerrar_Recusados(bool comFaixa)
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, comFaixa ? UmaSoPessoaDecideComFaixa() : UmaSoPessoaDecide(), formaDeAtribuicao: Escolha);
        await LerAsync(cenario.AssumirAsync(cenario.Integrante), HttpStatusCode.Created);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Integrante);

        await ExigirRecusaAsync(cenario.VotarAsync(cenario.Integrante, proposta, "FAVORAVEL"),
            HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.BancaSemVotacao);
        await ExigirRecusaAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta),
            HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.BancaSemVotacao);

        (await cenario.PropostaGravadaAsync()).Votos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A vice-presidência passa o recurso a uma pessoa da banca")]
    public async Task VicePresidencia_PassaORecurso()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental);

        await LerAsync(cenario.AtribuirAsync(cenario.Vice, cenario.Integrante.Id), HttpStatusCode.Created);

        await cenario.PropostaRegistradaAsync(cenario.Integrante);
    }

    [Fact(DisplayName = "Quem substitui a presidência passa o recurso enquanto a substitui")]
    public async Task SubstitutoDaPresidencia_PassaORecurso()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await cenario.SubstituirAsync(cenario.Presidencia, suplente);

        await LerAsync(cenario.AtribuirAsync(suplente, cenario.Integrante.Id), HttpStatusCode.Created);

        await cenario.PropostaRegistradaAsync(cenario.Integrante);
    }

    [Fact(DisplayName = "O recurso de quem está substituído passa a outra pessoa, que o decide")]
    public async Task RecursoDeQuemFoiSubstituido_PassaAOutraPessoa()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental);
        Guid primeira = (await LerAsync(cenario.AtribuirAsync(cenario.Presidencia, cenario.Integrante.Id), HttpStatusCode.Created))
            .GetProperty("atribuicaoId").GetGuid();
        DesignacaoNaBanca suplente = await cenario.DesignarSoParaJulgarAsync(TitularidadeNaBanca.Suplente);
        await cenario.SubstituirOIntegranteAsync(suplente);
        Guid motivo = await cenario.EscolherMotivoAsync();

        await LerAsync(cenario.AtribuirAsync(cenario.Presidencia, suplente.Id, primeira), HttpStatusCode.Created);

        Guid proposta = await cenario.PropostaRegistradaAsync(suplente);
        await LerAsync(cenario.DecidirAsync(suplente, proposta, motivo), HttpStatusCode.Created);
    }

    [Fact(DisplayName = "Quem conduz a banca passa o recurso de uma pessoa a outra, com a justificativa cifrada, e só a última age nele")]
    public async Task Presidencia_PassaORecurso()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental);
        await ExigirRecusaAsync(cenario.AssumirAsync(cenario.Integrante),
            HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.NaoPermiteAssumir);
        Guid primeira = (await LerAsync(cenario.AtribuirAsync(cenario.Presidencia, cenario.Integrante.Id), HttpStatusCode.Created))
            .GetProperty("atribuicaoId").GetGuid();

        await ExigirRecusaAsync(cenario.AtribuirAsync(cenario.Presidencia, cenario.Vice.Id),
            HttpStatusCode.Conflict, JulgamentoDeRecursoErrorCodes.AtribuicaoMudou);
        await LerAsync(cenario.AtribuirAsync(cenario.Presidencia, cenario.Vice.Id, primeira), HttpStatusCode.Created);

        await ExigirRecusaAsync(cenario.RegistrarPropostaAsync(cenario.Integrante),
            HttpStatusCode.Conflict, JulgamentoDeRecursoErrorCodes.NaoEstaComVoce);
        await cenario.PropostaRegistradaAsync(cenario.Vice);
        AtribuicaoDoJulgamento vigente = (await cenario.JulgamentoGravadoAsync()).AtribuicaoVigente!;
        (vigente.DesignacaoId, vigente.AtribuicaoAnteriorId, vigente.AtribuidaPorContaId)
            .Should().Be((cenario.Vice.Id, primeira, cenario.Presidencia.Pessoa.ContaId));
        (await cenario.DecifrarAsync(vigente.Justificativa!)).Should().Be(Justificativa);
    }

    [Fact(DisplayName = "Quando a consulta diz que a pessoa pode assumir o recurso, o pedido é aceito, e depois ela não pode mais")]
    public async Task PodeAssumir_AssuncaoAceita()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental, Escolha);
        (await PodeAssumirAsync(cenario, cenario.Integrante)).Should().BeTrue();

        await LerAsync(cenario.AssumirAsync(cenario.Integrante), HttpStatusCode.Created);

        (await PodeAssumirAsync(cenario, cenario.Integrante)).Should().BeFalse();
    }

    [Fact(DisplayName = "Quem conduz a banca vê quem pode receber o recurso, e cada pessoa listada é aceita na atribuição")]
    public async Task PessoasQuePodemReceber_SaoAceitasNaAtribuicao()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental);
        Guid[] listadas = await PessoasQuePodemReceberAsync(cenario);
        listadas.Should().Equal(cenario.Presidencia.Id, cenario.Vice.Id, cenario.Integrante.Id);

        Guid? vista = null;
        foreach (Guid designacaoId in listadas)
        {
            vista = (await LerAsync(cenario.AtribuirAsync(cenario.Presidencia, designacaoId, vista), HttpStatusCode.Created))
                .GetProperty("atribuicaoId").GetGuid();
        }

        (await PessoasQuePodemReceberAsync(cenario)).Should().Equal(cenario.Presidencia.Id, cenario.Vice.Id);
    }

    [Fact(DisplayName = "O integrante que não conduz a banca não vê quem pode receber o recurso")]
    public async Task PessoasQuePodemReceber_DeQuemNaoConduz_Recusada()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental);

        await LerAsync(cenario.ListarPessoasQuePodemReceberAsync(cenario.Integrante), HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Passar o recurso à designação de outra banca é recusado, e nada é gravado")]
    public async Task Passar_DesignacaoDeOutraBanca_Recusada()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental);

        // A presidência da banca de homologação do mesmo processo: designação real, de outra banca.
        await ExigirRecusaAsync(cenario.AtribuirAsync(cenario.Presidencia, cenario.Processo.Presidencia.Id),
            HttpStatusCode.UnprocessableEntity, AvaliacaoDaConvocacaoErrorCodes.DestinoIndisponivel);

        (await cenario.JulgamentoGravadoAsync()).Atribuicoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Assumir e passar o recurso repetidos com a mesma chave devolvem a mesma resposta e não gravam outra atribuição")]
    public async Task AssumirEPassar_MesmaChave_RepetemAResposta()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental, Escolha);

        Guid assumida = await AtribuicaoRepetidaAsync(chave => cenario.AssumirAsync(cenario.Integrante, chave));
        Guid passada = await AtribuicaoRepetidaAsync(
            chave => cenario.AtribuirAsync(cenario.Presidencia, cenario.Vice.Id, assumida, chave: chave));

        (await cenario.JulgamentoGravadoAsync()).Atribuicoes.Select(static gravada => gravada.Id)
            .Should().BeEquivalentTo([assumida, passada]);
    }

    [Fact(DisplayName = "Na banca que vota, ninguém assume o recurso")]
    public async Task BancaQueVota_NaoSeAssume()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, formaDeAtribuicao: Escolha);

        await ExigirRecusaAsync(cenario.AssumirAsync(cenario.Integrante),
            HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.BancaComVotacao);
    }

    /// <summary>Envia o pedido duas vezes com a mesma chave, confere que a resposta se repete e devolve a atribuição dela.</summary>
    private static async Task<Guid> AtribuicaoRepetidaAsync(Func<string, Task<HttpResponseMessage>> pedir)
    {
        string chave = Guid.NewGuid().ToString();
        JsonElement primeira = await LerAsync(pedir(chave), HttpStatusCode.Created);
        JsonElement repetida = await LerAsync(pedir(chave), HttpStatusCode.Created);
        repetida.GetRawText().Should().Be(primeira.GetRawText());
        return primeira.GetProperty("atribuicaoId").GetGuid();
    }

    private static async Task<bool> PodeAssumirAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca quem) =>
        (await LerAsync(cenario.ConsultarAsync(quem), HttpStatusCode.OK)).GetProperty("atribuicao").GetProperty("podeAssumir").GetBoolean();

    private static async Task<Guid[]> PessoasQuePodemReceberAsync(CenarioDaVotacaoPelaApi cenario) =>
        [.. (await LerAsync(cenario.ListarPessoasQuePodemReceberAsync(cenario.Presidencia), HttpStatusCode.OK))
            .EnumerateArray().Select(static pessoa => pessoa.GetProperty("designacaoId").GetGuid())];

    private static void ExigirConsultaDeUmaSoPessoa(JsonElement consulta)
    {
        consulta.GetProperty("decididoPorUmaPessoa").GetBoolean().Should().BeTrue();
        consulta.GetProperty("minhaParticipacao").GetProperty("conduz").GetBoolean().Should().BeTrue();
        consulta.GetProperty("atribuicao").GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("COM_VOCE");
        consulta.GetProperty("votos").GetArrayLength().Should().Be(0);
    }
}

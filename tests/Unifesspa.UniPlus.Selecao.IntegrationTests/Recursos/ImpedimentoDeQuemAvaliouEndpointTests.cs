namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

/// <summary>
/// O recurso de quem a banca avaliou, pela API: a banca que declara o impedimento deixa de ver o julgamento quando um integrante
/// dela avaliou a pessoa, e a que não declara julga como na análise documental (UNI-REQ-0477).
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ImpedimentoDeQuemAvaliouEndpointTests(CascadingFixture fixture)
{
    private const string NaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private const string Escolha = "ESCOLHA_DO_AVALIADOR";

    [Fact(DisplayName = "Quando quem deu o parecer passa a integrar a banca que impede, o julgamento some para a banca inteira")]
    public async Task IntegranteAvaliou_BancaNaoVeOJulgamento()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, materia: TipoMotivoDeDecisao.HomologacaoDasInscricoes, daChamada: true, impedeQuemAvaliou: true);
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Presidencia);

        await cenario.IncluirNaBancaAsync(cenario.Processo.Presidencia.Pessoa);

        await ExigirRecusaAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.NotFound, NaoEncontrado);
        await ExigirRecusaAsync(cenario.ListarPessoasQuePodemReceberAsync(cenario.Presidencia), HttpStatusCode.NotFound, NaoEncontrado);
        await ExigirRecusaAsync(cenario.VotarAsync(cenario.Vice, proposta, "FAVORAVEL"), HttpStatusCode.NotFound, NaoEncontrado);
        await ExigirRecusaAsync(cenario.RegistrarPropostaAsync(cenario.Presidencia), HttpStatusCode.NotFound, NaoEncontrado);
        (await LerAsync(cenario.ListarAsync(cenario.Vice), HttpStatusCode.OK)).GetArrayLength().Should().Be(0);
        (await cenario.PropostaGravadaAsync()).Votos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Substituído quem avaliou por um suplente que não avaliou, a mesma banca volta a julgar o recurso")]
    public async Task QuemAvaliouSubstituido_AMesmaBancaVoltaAJulgar()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, materia: TipoMotivoDeDecisao.HomologacaoDasInscricoes, daChamada: true, impedeQuemAvaliou: true);
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);
        DesignacaoNaBanca queAvaliou = await cenario.IncluirNaBancaAsync(cenario.Processo.Presidencia.Pessoa);
        await ExigirRecusaAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.NotFound, NaoEncontrado);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);

        await cenario.SubstituirAsync(queAvaliou, suplente);

        await LerAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.OK);
        (await LerAsync(cenario.ListarAsync(cenario.Vice), HttpStatusCode.OK)).GetArrayLength().Should().Be(1);
        await cenario.PropostaRegistradaAsync(cenario.Presidencia);
    }

    [Fact(DisplayName = "Quem avaliou e não integra a banca não a impede de julgar")]
    public async Task AvaliadorDeFora_BancaJulga()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, materia: TipoMotivoDeDecisao.HomologacaoDasInscricoes, daChamada: true, impedeQuemAvaliou: true);
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);

        await cenario.PropostaRegistradaAsync(cenario.Presidencia);

        (await LerAsync(cenario.ListarAsync(cenario.Vice), HttpStatusCode.OK)).GetArrayLength().Should().Be(1);
    }

    [Fact(DisplayName = "Sem o registro de quem avaliou, a banca que impede vê o julgamento e nenhum ato é aceito")]
    public async Task SemRegistro_NaoJulga()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, materia: TipoMotivoDeDecisao.HomologacaoDasInscricoes, daChamada: true, impedeQuemAvaliou: true);

        await LerAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.OK);
        await ExigirRecusaAsync(cenario.RegistrarPropostaAsync(cenario.Presidencia),
            HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada);
    }

    [Fact(DisplayName =
        "Na banca que não declara a opção, em que uma só pessoa decide, quem deu o parecer na análise documental da pessoa assume e decide o recurso dela")]
    public async Task SemDeclaracaoEUmaSoPessoa_QuemDeuOParecerAssumeEDecide()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, DecisaoPorUmaSoPessoaEndpointTests.UmaSoPessoaDecide(),
            TipoMotivoDeDecisao.AnaliseDocumental, Escolha, daChamada: true);
        (DesignacaoNaBanca naAnalise, DesignacaoNaBanca noRecurso) = await cenario.DesignarNasDuasBancasAsync();
        await cenario.AvaliadaPorAsync(naAnalise);
        Guid motivo = await cenario.EscolherMotivoAsync(SentidoDoMotivo.Desfavoravel);

        await LerAsync(cenario.AssumirAsync(noRecurso), HttpStatusCode.Created);
        Guid proposta = await cenario.PropostaRegistradaAsync(noRecurso);
        await LerAsync(cenario.DecidirAsync(noRecurso, proposta, motivo), HttpStatusCode.Created);

        (await cenario.JulgamentoGravadoAsync()).Decisao!.DecididaPorContaId.Should().Be(naAnalise.Pessoa.ContaId);
    }
}

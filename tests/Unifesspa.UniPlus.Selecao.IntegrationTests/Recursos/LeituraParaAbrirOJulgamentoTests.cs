namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>O que se lê do banco para levar um recurso a julgamento: as decisões pendentes e o último julgamento de cada uma.</summary>
[Trait("Category", "Integration")]
public sealed class LeituraParaAbrirOJulgamentoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "A decisão recorrida deixa de ser pendente quando um julgamento a reúne")]
    public async Task DecisaoReunida_NaoEPendente()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.Classificacao);
        RecursoApresentado outro = await cenario.RecorrerEmOutroPrazoAsync();
        JulgamentoDeRecurso aberto = await cenario.LerAsync(await cenario.AbrirAsync());

        (await PendentesAsync(cenario, cenario.Apresentado)).Should().BeEmpty();
        (await PendentesAsync(cenario, outro)).Should().Equal(outro.Decisoes[0].Id);
        aberto.Recursos.Should().ContainSingle().Which.DecisaoRecorridaId.Should().Be(cenario.Apresentado.Decisoes[0].Id);
    }

    [Fact(DisplayName = "O recurso não é encontrado pelo identificador de outro processo")]
    public async Task OutroProcesso_NaoEncontra()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.Classificacao);
        await using UniPlusDbContext contexto = cenario.CriarContexto();

        (await cenario.Repositorio(contexto).ListarDecisoesSemJulgamentoAsync(Guid.CreateVersion7(), cenario.Apresentado.Id)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O último julgamento é o seguinte ao decidido, e o decidido volta com o encaminhamento e sem o resultado decifrado")]
    public async Task UltimoJulgamento_EOSeguinteAoDecidido()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.AnaliseDocumental);
        (await UltimoAsync(cenario)).Should().BeNull();
        Guid decididoId = await cenario.AbrirEDecidirAsync();
        JulgamentoDeRecurso? decidido = await UltimoAsync(cenario);
        Assert.NotNull(decidido);

        JulgamentoDeRecurso seguinte = decidido.AbrirSeguinte(decidido.AbertoEm.AddDays(1));
        await cenario.AdicionarAsync(seguinte);

        decidido.Id.Should().Be(decididoId);
        (decidido.Recursos.Count, decidido.Encaminhamentos.Count).Should().Be((1, 1));
        Assert.NotNull(decidido.Decisao);
        decidido.Decisao.Invoking(static decisao => decisao.Sentido).Should().Throw<InvalidOperationException>();
        ((await UltimoAsync(cenario))?.Id).Should().Be(seguinte.Id);
    }

    [Fact(DisplayName = "O último julgamento volta com a proposta, e encaminhá-lo à mesma banca e versão grava outro encaminhamento sem ela")]
    public async Task UltimoJulgamentoComProposta_EncaminhadoDeNovo_DeixaAPropostaParaTras()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.AnaliseDocumental);
        Guid id = await cenario.AbrirAsync();
        await cenario.PraticarAsync(id, julgamento => cenario.Propor(julgamento, itemMelhora: true));
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Presidencia, SentidoDoMotivo.Favoravel));

        await EncaminharOUltimoAsync(cenario);

        JulgamentoDeRecurso relido = await cenario.LerAsync(id);
        relido.Encaminhamentos.Select(static encaminhamento => encaminhamento.Numero).Should().BeEquivalentTo([1, 2]);
        relido.Propostas.Should().ContainSingle().Which.Votos.Should().ContainSingle();
        relido.PropostaAtual.Should().BeNull();
    }

    [Fact(DisplayName = "A outra decisão contestada pela mesma inscrição não acha este julgamento")]
    public async Task OutraDecisaoContestada_NaoAcha()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.Classificacao);
        await cenario.AbrirAsync();
        DecisaoContestada contestada = cenario.Apresentado.Decisoes[0].Decisao;

        (await UltimoAsync(cenario, contestada)).Should().NotBeNull();
        (await UltimoAsync(cenario, DecisaoContestada.Criar(contestada.Lugar, contestada.TipoDeDecisao,
            AlvoDoProcedimentoDeRecurso.DoItem(Guid.CreateVersion7()), chamadaId: null))).Should().BeNull();
        (await UltimoAsync(cenario, DecisaoContestada.Criar(contestada.Lugar, contestada.TipoDeDecisao, alvo: null, Guid.CreateVersion7()))).Should().BeNull();
    }

    private static async Task<IEnumerable<Guid>> PendentesAsync(CenarioDoJulgamentoEmCurso cenario, RecursoApresentado recurso)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        return (await cenario.Repositorio(contexto).ListarDecisoesSemJulgamentoAsync(recurso.ProcessoSeletivoId, recurso.Id))
            .Select(static decisao => decisao.Id);
    }

    private static async Task EncaminharOUltimoAsync(CenarioDoJulgamentoEmCurso cenario)
    {
        RecursoApresentado recurso = cenario.Apresentado;
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentosDeRecursoRepository repositorio = cenario.Repositorio(contexto);
        JulgamentoDeRecurso? ultimo = await repositorio
            .ObterUltimoSemResultadoAsync(recurso.ProcessoSeletivoId, recurso.InscricaoId, recurso.Decisoes[0].Decisao);
        Assert.NotNull(ultimo);
        cenario.Encaminhar(ultimo);
        await repositorio.PrepararGravacaoAsync(ultimo);
        await contexto.SaveChangesAsync();
    }

    private static async Task<JulgamentoDeRecurso?> UltimoAsync(CenarioDoJulgamentoEmCurso cenario, DecisaoContestada? contestada = null)
    {
        RecursoApresentado recurso = cenario.Apresentado;
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        return await cenario.Repositorio(contexto)
            .ObterUltimoSemResultadoAsync(recurso.ProcessoSeletivoId, recurso.InscricaoId, contestada ?? recurso.Decisoes[0].Decisao);
    }
}

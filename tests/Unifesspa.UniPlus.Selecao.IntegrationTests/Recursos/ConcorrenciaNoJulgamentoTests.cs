namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>De dois atos que não se viram, o banco grava um e recusa o outro pela chave única que a porta nomeia.</summary>
[Trait("Category", "Integration")]
public sealed class ConcorrenciaNoJulgamentoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "Dois votos no mesmo lugar: grava um")]
    public async Task DoisVotosNoMesmoLugar_GravaUm()
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync();
        await cenario.PraticarAsync(id, julgamento => cenario.Propor(julgamento, itemMelhora: true));

        await ExigirQueSoUmGraveAsync(cenario, id, julgamento => cenario.Votar(julgamento, cenario.Integrante, Favoravel), IJulgamentosDeRecurso.ChaveDoLugarDoVoto);

        (await cenario.LerAsync(id)).PropostaAtual!.Votos.Should().ContainSingle();
    }

    [Fact(DisplayName = "Duas propostas, dois encerramentos, duas decisões: grava uma de cada")]
    public async Task AtosRepetidosAteADecisao_GravaUmDeCada()
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync();

        await ExigirQueSoUmGraveAsync(cenario, id, julgamento => cenario.Propor(julgamento, itemMelhora: true), IJulgamentosDeRecurso.ChaveDoNumeroDaProposta);
        await VotarAsync(cenario, id);
        await ExigirQueSoUmGraveAsync(cenario, id, cenario.Encerrar, IJulgamentosDeRecurso.ChaveDaVotacaoDaProposta);
        await ExigirQueSoUmGraveAsync(cenario, id, cenario.Decidir, IJulgamentosDeRecurso.ChaveDaDecisaoDoJulgamento);

        (await cenario.LerAsync(id)).Decisao.Should().NotBeNull();
    }

    [Fact(DisplayName = "Duas devoluções da mesma proposta: grava uma")]
    public async Task DuasDevolucoes_GravaUma()
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync();
        await cenario.PraticarAsync(id, julgamento => cenario.Propor(julgamento, itemMelhora: true));

        await ExigirQueSoUmGraveAsync(cenario, id, cenario.Devolver, IJulgamentosDeRecurso.ChaveDaDevolucaoDaProposta);
    }

    [Fact(DisplayName = "Dois julgamentos da mesma decisão contestada: grava um")]
    public async Task DoisJulgamentosDaMesmaDecisao_GravaUm()
    {
        (CenarioDoJulgamentoEmCurso cenario, _) = await AbertoAsync();

        await CenarioDoJulgamentoEmCurso.ExigirChaveRepetidaAsync(cenario.AbrirAsync, IJulgamentosDeRecurso.ChaveDaDecisaoContestada);
    }

    private async Task<(CenarioDoJulgamentoEmCurso Cenario, Guid JulgamentoId)> AbertoAsync()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.AnaliseDocumental);
        return (cenario, await cenario.AbrirAsync());
    }

    private static async Task VotarAsync(CenarioDoJulgamentoEmCurso cenario, Guid id)
    {
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Presidencia, Favoravel));
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Integrante, Favoravel));
    }

    /// <summary>Lê o julgamento antes de outro contexto praticar e gravar o ato, e só depois pratica o mesmo ato.</summary>
    private static async Task ExigirQueSoUmGraveAsync(CenarioDoJulgamentoEmCurso cenario, Guid id, Action<JulgamentoDeRecurso> ato, string chave)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentosDeRecursoRepository repositorio = cenario.Repositorio(contexto);
        JulgamentoDeRecurso atrasado = await cenario.ObterAsync(repositorio, id);
        await cenario.PraticarAsync(id, ato);

        ato(atrasado);
        await repositorio.PrepararGravacaoAsync(atrasado);

        await CenarioDoJulgamentoEmCurso.ExigirChaveRepetidaAsync(() => contexto.SaveChangesAsync(), chave);
    }
}

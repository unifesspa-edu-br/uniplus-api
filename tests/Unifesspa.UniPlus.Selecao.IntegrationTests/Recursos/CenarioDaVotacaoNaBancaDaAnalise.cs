namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed partial class CenarioDaVotacaoPelaApi
{
    internal static async Task<CenarioDaVotacaoPelaApi> NaBancaDaAnaliseAsync(CascadingFixture fixture, string? criterio, bool? redesignar)
    {
        RegraDeDeliberacao regra = DecisaoPorUmaSoPessoaEndpointTests.UmaSoPessoaDecide();
        CenarioDeDesignacaoParaAutorizacao processo = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString), 3650,
            declararNoProcesso: declarado => DeclararNaAnalise(declarado, criterio, redesignar), regrasDaFase: (null, regra));
        JulgamentoDeRecurso julgamento = await JulgamentoComRecursoNoBanco.GravarContraAsync(fixture.Factory.Services, processo,
            PersonasDeTeste.FernandaDrumond, DateTimeOffset.UtcNow.AddHours(-1),
            await DecisaoDeUmaChamadaAsync(processo, TipoMotivoDeDecisao.HomologacaoDasInscricoes), processo.Banca.BancaId);
        CenarioDaVotacaoPelaApi cenario = new(fixture, processo, processo.Banca, julgamento) { Presidencia = processo.Presidencia };
        await cenario.PrepararIntegrantesDaAnaliseAsync();
        return cenario;
    }

    private async Task PrepararIntegrantesDaAnaliseAsync()
    {
        await RevogarAsync(Processo.Presidencia);
        await RevogarAsync(Processo.VicePresidencia);
        Presidencia = await DesignarAsync(FuncaoNaBanca.Presidencia);
        Vice = await DesignarAsync(FuncaoNaBanca.VicePresidencia);
        Integrante = await DesignarAsync(FuncaoNaBanca.Integrante);
    }

    private static void DeclararNaAnalise(ProcessoSeletivo processo, string? criterio, bool? redesignar)
    {
        BancaRequerida banca = processo.CronogramaFases.Single().BancasRequeridas
            .Single(static item => item.Tipo.Codigo == TipoDeBanca.HomologacaoDasInscricoes);
        banca.DeclararDistribuicaoDosCadastros(null, "ESCOLHA_DO_AVALIADOR", "banca", criterio).IsSuccess.Should().BeTrue();
        banca.DeclararRedesignacao(null, redesignar);
        banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.PropriaBanca);
    }

    internal async Task RevogarAsync(DesignacaoNaBanca designacao)
    {
        designacao.Revogar(Presidencia.Pessoa, DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        await Processo.Contexto.SaveChangesAsync();
    }
}

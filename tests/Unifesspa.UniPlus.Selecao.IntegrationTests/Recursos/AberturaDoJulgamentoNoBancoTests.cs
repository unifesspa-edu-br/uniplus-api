namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDoRecursoGravado;

/// <summary>Cada decisão contestada fica em um só julgamento, mesmo com a mensagem repetida ou com duas ao mesmo tempo.</summary>
[Trait("Category", "Integration")]
public sealed class AberturaDoJulgamentoNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "A mensagem repetida em sequência abre um julgamento por decisão e não muda mais nada")]
    public async Task MensagemRepetidaEmSequencia_AbreUmPorDecisao()
    {
        CenarioDoRecursoGravado cenario = await CriarAsync(fixture);
        RecursoApresentado recurso = await cenario.GravarAsync(Envio(Texto, Classificacao, Homologacao));

        await ConsumirAsync(recurso);
        IReadOnlyList<JulgamentoDeRecurso> depoisDaPrimeira = await JulgamentosAsync(recurso);
        await ConsumirAsync(recurso);

        depoisDaPrimeira.Select(static julgamento => julgamento.Contestada).Should().BeEquivalentTo([Classificacao, Homologacao]);
        depoisDaPrimeira.Should().OnlyContain(static julgamento => julgamento.Recursos.Count == 1);
        (await JulgamentosAsync(recurso)).Select(static julgamento => (julgamento.Id, julgamento.Recursos.Count))
            .Should().BeEquivalentTo(depoisDaPrimeira.Select(static julgamento => (julgamento.Id, 1)));
    }

    [Fact(DisplayName = "Com a mesma mensagem duas vezes ao mesmo tempo, uma grava, a outra falha pela chave única, e a repetição não muda nada")]
    public async Task MesmaMensagemAoMesmoTempo_GravaUma()
    {
        CenarioDoRecursoGravado cenario = await CriarAsync(fixture);
        RecursoApresentado recurso = await cenario.GravarAsync();

        await ExigirQueASegundaFalheAsync(primeira: recurso, segunda: recurso);
        await ConsumirAsync(recurso);

        (await JulgamentosAsync(recurso)).Should().ContainSingle().Which.Recursos.Should().ContainSingle();
    }

    [Fact(DisplayName = "A mensagem que falha em uma das decisões não grava nenhuma, e a repetição grava todas")]
    public async Task FalhaEmUmaDecisao_NaoGravaNenhuma()
    {
        CenarioDoRecursoGravado cenario = await CriarAsync(fixture);
        RecursoApresentado comDuas = await cenario.GravarAsync(Envio(Texto, Classificacao, Homologacao));
        RecursoApresentado comUma = await (await cenario.EmOutroPrazoAsync()).GravarAsync(Envio(Texto, Homologacao));

        await ExigirQueASegundaFalheAsync(primeira: comUma, segunda: comDuas);
        (await JulgamentosAsync(comDuas)).Should().ContainSingle().Which.Contestada.Should().Be(Homologacao);
        await ConsumirAsync(comDuas);

        (await JulgamentosAsync(comDuas)).Select(static julgamento => (julgamento.Contestada, julgamento.Recursos.Count))
            .Should().BeEquivalentTo([(Classificacao, 1), (Homologacao, 2)]);
    }

    [Fact(DisplayName = "A alteração que acrescenta uma decisão abre o julgamento dela e mantém o que já estava aberto")]
    public async Task AlteracaoComOutraDecisao_AbreODela()
    {
        CenarioDoRecursoGravado cenario = await CriarAsync(fixture);
        RecursoApresentado recurso = await cenario.GravarAsync();
        await ConsumirAsync(recurso);
        Guid daClassificacao = (await JulgamentosAsync(recurso)).Single().Id;

        await cenario.AcrescentarVersaoAsync(recurso, Envio(Texto, Classificacao, Homologacao));
        await ConsumirAsync(recurso);

        IReadOnlyList<JulgamentoDeRecurso> julgamentos = await JulgamentosAsync(recurso);
        julgamentos.Select(static julgamento => (julgamento.Contestada, julgamento.Recursos.Count))
            .Should().BeEquivalentTo([(Classificacao, 1), (Homologacao, 1)]);
        julgamentos.Should().ContainSingle(julgamento => julgamento.Id == daClassificacao);
    }

    [Fact(DisplayName = "O recurso contra decisão já julgada abre o julgamento seguinte, e o decidido fica como estava")]
    public async Task DecisaoJaJulgada_AbreOSeguinte()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.AnaliseDocumental);
        Guid decididoId = await cenario.AbrirEDecidirAsync();
        RecursoApresentado novo = await cenario.RecorrerEmOutroPrazoAsync();

        await ConsumirAsync(novo);

        IReadOnlyList<JulgamentoDeRecurso> julgamentos = await JulgamentosAsync(novo);
        julgamentos.Should().HaveCount(2);
        JulgamentoDeRecurso seguinte = julgamentos.Single(julgamento => julgamento.AnteriorId == decididoId);
        seguinte.Recursos.Should().ContainSingle().Which.DecisaoRecorridaId.Should().Be(novo.Decisoes[0].Id);
        (await cenario.LerAsync(decididoId)).Recursos.Should().ContainSingle().Which.DecisaoRecorridaId.Should().Be(cenario.Apresentado.Decisoes[0].Id);
    }

    /// <summary>A segunda só chega à gravação com a primeira gravada e não confirmada, e por isso não a viu na leitura.</summary>
    private async Task ExigirQueASegundaFalheAsync(RecursoApresentado primeira, RecursoApresentado segunda)
    {
        await using ConsumoDoRecursoApresentado queGrava = await IniciarAsync();
        await queGrava.ConsumirAsync(primeira);
        await using ConsumoDoRecursoApresentado queFalha = await IniciarAsync();
        Task espera = queFalha.ConsumirAsync(segunda);
        await queGrava.AguardarOutraSessaoEsperandoAsync();
        await queGrava.ConfirmarAsync();

        await CenarioDoJulgamentoEmCurso.ExigirChaveRepetidaAsync(() => espera, IJulgamentosDeRecurso.ChaveDaDecisaoContestada);
    }

    private async Task ConsumirAsync(RecursoApresentado recurso)
    {
        await using ConsumoDoRecursoApresentado consumo = await IniciarAsync();
        await consumo.ConsumirAsync(recurso);
        await consumo.ConfirmarAsync();
    }

    // O edital do PSR não declara as fases destas decisões, e os julgamentos ficam abertos sem banca.
    private Task<ConsumoDoRecursoApresentado> IniciarAsync()
    {
        UniPlusDbContext contexto = fixture.CreateDbContext();
        return ConsumoDoRecursoApresentado.IniciarAsync(
            contexto, new JulgamentosDeRecursoRepository(contexto, fixture.Encryption, fixture.BlindIndex), EditalEmVigorDeTeste.Psr());
    }

    private async Task<IReadOnlyList<JulgamentoDeRecurso>> JulgamentosAsync(RecursoApresentado recurso)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await contexto.JulgamentosDeRecurso.AsNoTracking().Include(static julgamento => julgamento.Recursos)
            .Where(julgamento => julgamento.InscricaoId == recurso.InscricaoId).ToListAsync();
    }
}

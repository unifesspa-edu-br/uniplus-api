namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>A contagem, por prazo de recurso, dos recursos do processo que ainda esperam julgamento.</summary>
[Trait("Category", "Integration")]
public sealed class RecursosSemDecisaoPorPrazoNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "A votação em andamento mantém o recurso na contagem")]
    public async Task VotacaoEmAndamento_ContaORecurso()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.Classificacao);
        Guid julgamento = await cenario.AbrirAsync();
        await cenario.PraticarAsync(julgamento, cenario.Propor);
        await cenario.PraticarAsync(julgamento, proposto => cenario.Votar(proposto, cenario.Presidencia, cenario.Motivo.Sentido));

        (await ContarAsync(cenario.Apresentado.ProcessoSeletivoId)).Should().BeEquivalentTo(
            new Dictionary<Guid, int> { [cenario.Apresentado.PrazoDeRecursoId] = 1 });
    }

    [Fact(DisplayName = "Conta o recurso sem julgamento e o de julgamento em curso, e deixa de contar o decidido")]
    public async Task RecursoContaAteADecisao()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.Classificacao);
        Guid processo = cenario.Apresentado.ProcessoSeletivoId;
        Guid prazo = cenario.Apresentado.PrazoDeRecursoId;
        (await ContarAsync(processo)).Should().BeEquivalentTo(new Dictionary<Guid, int> { [prazo] = 1 });

        Guid julgamento = await cenario.AbrirAsync();
        (await ContarAsync(processo)).Should().BeEquivalentTo(new Dictionary<Guid, int> { [prazo] = 1 });

        await DecidirAsync(cenario, julgamento);

        (await ContarAsync(processo)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O recurso já decidido não volta a contar quando outro recurso abre o julgamento seguinte")]
    public async Task JulgamentoSeguinte_ContaSoORecursoNovo()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.AnaliseDocumental);
        Guid decidido = await cenario.AbrirEDecidirAsync();
        RecursoApresentado novo = await cenario.RecorrerEmOutroPrazoAsync();
        JulgamentoDeRecurso seguinte = (await cenario.LerAsync(decidido)).AbrirSeguinte(novo.ApresentadoEm);
        seguinte.Receber(novo.Decisoes[0]);
        cenario.Encaminhar(seguinte);
        await cenario.AdicionarAsync(seguinte);

        (await ContarAsync(novo.ProcessoSeletivoId)).Should().BeEquivalentTo(
            new Dictionary<Guid, int> { [novo.PrazoDeRecursoId] = 1 });
    }

    [Fact(DisplayName = "O recurso com uma decisão julgada e outra sem decisão continua contando, uma vez só")]
    public async Task DecisaoQueFalta_MantemORecursoNaContagem()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        Guid processo = cenario.Identificadores["processo"];
        (await ContarAsync(processo)).Values.Should().Equal(1);

        await cenario.IncluirAsync("recursos_do_julgamento");

        (await ContarAsync(processo)).Values.Should().Equal(1);
    }

    [Fact(DisplayName = "Cada prazo tem a sua contagem, e o recurso de duas decisões conta uma vez")]
    public async Task CadaPrazo_TemASuaContagem()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        RecursoApresentado primeiro = await cenario.GravarAsync(CenarioDoRecursoGravado.Envio(
            CenarioDoRecursoGravado.Texto, CenarioDoRecursoGravado.Classificacao, CenarioDoRecursoGravado.Homologacao));
        RecursoApresentado segundo = await (await cenario.EmOutroPrazoAsync()).GravarAsync();

        (await ContarAsync(primeiro.ProcessoSeletivoId)).Should().BeEquivalentTo(
            new Dictionary<Guid, int> { [primeiro.PrazoDeRecursoId] = 1, [segundo.PrazoDeRecursoId] = 1 });
    }

    private static async Task DecidirAsync(CenarioDoJulgamentoEmCurso cenario, Guid julgamento)
    {
        await cenario.PraticarAsync(julgamento, cenario.Propor);
        await cenario.PraticarAsync(julgamento, proposto => cenario.Votar(proposto, cenario.Presidencia, cenario.Motivo.Sentido));
        await cenario.PraticarAsync(julgamento, proposto => cenario.Votar(proposto, cenario.Integrante, cenario.Motivo.Sentido));
        await cenario.PraticarAsync(julgamento, cenario.Encerrar);
        await cenario.PraticarAsync(julgamento, cenario.Decidir);
    }

    private async Task<IReadOnlyDictionary<Guid, int>> ContarAsync(Guid processoSeletivoId)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await new JulgamentosDeRecursoRepository(contexto, fixture.Encryption, fixture.BlindIndex)
            .ContarRecursosSemDecisaoPorPrazoAsync(processoSeletivoId);
    }
}

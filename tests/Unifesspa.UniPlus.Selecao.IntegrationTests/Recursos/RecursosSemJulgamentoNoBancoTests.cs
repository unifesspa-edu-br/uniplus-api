namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>A procura, entre todos os processos, dos recursos com decisão fora de qualquer julgamento.</summary>
[Trait("Category", "Integration")]
public sealed class RecursosSemJulgamentoNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private const int SemLimite = 500;

    [Fact(DisplayName = "Traz os recursos sem julgamento de processos diferentes, do mais antigo ao mais novo, em uma linha cada")]
    public async Task ProcessosDiferentes_UmaLinhaPorRecurso()
    {
        CenarioDoRecursoGravado um = await CenarioDoRecursoGravado.CriarAsync(fixture);
        CenarioDoRecursoGravado outro = await CenarioDoRecursoGravado.CriarAsync(fixture);
        RecursoApresentado comDuasDecisoes = await um.GravarAsync(CenarioDoRecursoGravado.Envio(
            CenarioDoRecursoGravado.Texto, CenarioDoRecursoGravado.Classificacao, CenarioDoRecursoGravado.Homologacao));
        RecursoApresentado maisNovo = await outro.GravarAsync();

        IReadOnlyList<RecursoSemJulgamento> achados = await DosRecursosAsync(maisNovo.ApresentadoEm.AddSeconds(1), comDuasDecisoes, maisNovo);

        achados.Should().Equal(Esperando(comDuasDecisoes), Esperando(maisNovo));
    }

    [Fact(DisplayName = "Não traz o recurso recebido no instante informado ou depois dele")]
    public async Task RecursoRecente_NaoVem()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        RecursoApresentado recurso = await cenario.GravarAsync();

        (await DosRecursosAsync(recurso.ApresentadoEm, recurso)).Should().BeEmpty();
        (await DosRecursosAsync(recurso.ApresentadoEm.AddMilliseconds(1), recurso)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Não traz o recurso que um julgamento já reuniu")]
    public async Task RecursoReunido_NaoVem()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.Classificacao);
        DateTimeOffset depois = cenario.Apresentado.ApresentadoEm.AddMinutes(1);
        (await DosRecursosAsync(depois, cenario.Apresentado)).Should().ContainSingle();

        await cenario.AbrirAsync();

        (await DosRecursosAsync(depois, cenario.Apresentado)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A decisão acrescentada por alteração espera desde a versão em que entrou, e não desde a apresentação")]
    public async Task DecisaoAcrescentada_EsperaDesdeAVersaoDela()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        RecursoApresentado recurso = await cenario.GravarAsync(CenarioDoRecursoGravado.Envio(
            CenarioDoRecursoGravado.Texto, RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao));
        await ConsumoDoRecursoApresentado.ConsumirEConfirmarAsync(fixture, recurso, EditalEmVigorDeTeste.PsrComBancas());

        await cenario.AcrescentarVersaoAsync(recurso, CenarioDoRecursoGravado.Envio(
            CenarioDoRecursoGravado.Texto, RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao, CenarioDoRecursoGravado.Homologacao));

        DateTimeOffset naAlteracao = recurso.VersaoAtual.ApresentadaEm;
        (await DosRecursosAsync(naAlteracao, recurso)).Should().BeEmpty();
        (await DosRecursosAsync(naAlteracao.AddSeconds(1), recurso)).Should()
            .Equal(new RecursoSemJulgamento(recurso.ProcessoSeletivoId, recurso.Id, naAlteracao));
    }

    [Fact(DisplayName = "Traz no máximo a quantidade pedida")]
    public async Task Limite_RestringeOResultado()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        await cenario.GravarAsync();
        RecursoApresentado segundo = await (await cenario.EmOutroPrazoAsync()).GravarAsync();

        (await ListarAsync(segundo.ApresentadoEm.AddSeconds(1), limite: 1)).Should().ContainSingle();
    }

    private static RecursoSemJulgamento Esperando(RecursoApresentado recurso) =>
        new(recurso.ProcessoSeletivoId, recurso.Id, recurso.ApresentadoEm);

    // O banco é o mesmo para os testes da classe: cada um olha só os recursos que gravou.
    private async Task<IReadOnlyList<RecursoSemJulgamento>> DosRecursosAsync(DateTimeOffset recebidosAntesDe, params RecursoApresentado[] recursos)
    {
        HashSet<Guid> gravados = [.. recursos.Select(static recurso => recurso.Id)];
        return [.. (await ListarAsync(recebidosAntesDe, SemLimite)).Where(achado => gravados.Contains(achado.RecursoId))];
    }

    private async Task<IReadOnlyList<RecursoSemJulgamento>> ListarAsync(DateTimeOffset recebidosAntesDe, int limite)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await new JulgamentosDeRecursoRepository(contexto, fixture.Encryption, fixture.BlindIndex)
            .ListarRecursosSemJulgamentoAsync(recebidosAntesDe, limite);
    }
}

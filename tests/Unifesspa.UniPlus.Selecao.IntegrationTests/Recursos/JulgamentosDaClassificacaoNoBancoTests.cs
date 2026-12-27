namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

public sealed class JulgamentosDaClassificacaoNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "A seleção inclui o julgamento decidido do prazo e exclui o julgamento ainda sem decisão")]
    public async Task ListarDecididos_JulgamentoSemDecisao_NaoInclui()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.Classificacao);
        Guid julgamento = await cenario.AbrirAsync();
        (await ListarAsync(cenario.Apresentado.PrazoDeRecursoId)).Should().BeEmpty();

        await cenario.PraticarAsync(julgamento, cenario.Propor);
        await cenario.PraticarAsync(julgamento, item => cenario.Votar(item, cenario.Presidencia, cenario.Motivo.Sentido));
        await cenario.PraticarAsync(julgamento, item => cenario.Votar(item, cenario.Integrante, cenario.Motivo.Sentido));
        await cenario.PraticarAsync(julgamento, cenario.Encerrar);
        await cenario.PraticarAsync(julgamento, cenario.Decidir);

        (await ListarAsync(cenario.Apresentado.PrazoDeRecursoId)).Should().Equal((cenario.Apresentado.InscricaoId, julgamento, null));
    }

    [Fact(DisplayName = "A seleção inclui julgamento da chamada e exclui julgamento de outro prazo")]
    public async Task ListarDecididos_ChamadaEOutroPrazo_IncluiSomenteOPrazoPedido()
    {
        Guid chamadaId = Guid.CreateVersion7();
        CenarioDoJulgamentoEmCurso chamada = await CenarioDoJulgamentoEmCurso.CriarAsync(
            fixture, TipoMotivoDeDecisao.Classificacao, chamadaId: chamadaId);
        CenarioDoJulgamentoEmCurso outro = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.Classificacao);
        Guid julgamento = await chamada.AbrirEDecidirAsync();
        await outro.AbrirEDecidirAsync();

        (await ListarAsync(chamada.Apresentado.PrazoDeRecursoId)).Should().Equal((chamada.Apresentado.InscricaoId, julgamento, chamadaId));
    }

    private async Task<IReadOnlyList<(Guid InscricaoId, Guid JulgamentoId, Guid? ChamadaId)>> ListarAsync(Guid prazo)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await new JulgamentosDoDefinitivoRepository(contexto, fixture.Encryption, fixture.BlindIndex)
            .ListarDecididosDosPrazosAsync([prazo]);
    }
}

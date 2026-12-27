namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

[Trait("Category", "Integration")]
public sealed class DecisaoDaFaltaDeEnvioNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task Decidir_VotoDesfavoravelSemMotivo_GravaMotivoDaFaltaDeEnvio()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.AnaliseDocumental);
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.AnaliseDocumental.Codigo(),
            $"FALTA_{Guid.NewGuid():N}".ToUpperInvariant(), "Falta de envio", "SEM_ENVIO", SentidoDoMotivo.Desfavoravel)).Value!;
        await using (UniPlusDbContext contexto = cenario.CriarContexto()) { contexto.Add(motivo); await contexto.SaveChangesAsync(); }
        Guid julgamento = await cenario.AbrirAsync();
        await cenario.PraticarAsync(julgamento, cenario.Propor);
        await cenario.PraticarAsync(julgamento, atual => cenario.Votar(atual, cenario.Presidencia, SentidoDoMotivo.Desfavoravel));
        await cenario.PraticarAsync(julgamento, atual => cenario.Votar(atual, cenario.Integrante, SentidoDoMotivo.Desfavoravel));
        await cenario.PraticarAsync(julgamento, cenario.Encerrar);
        await cenario.PraticarAsync(julgamento, atual => cenario.DecidirPorFaltaDeEnvio(atual, motivo));
        (await cenario.LerAsync(julgamento)).Decisao!.MotivoId.Should().Be(motivo.Id);
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>O julgamento, relido do banco antes de cada ato, chega à decisão com o resultado em claro ou cifrado.</summary>
[Trait("Category", "Integration")]
public sealed class CicloDoJulgamentoGravadoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Theory(DisplayName = "A mudança de voto e a devolução da proposta favorável sem melhora voltam do banco como foram praticadas")]
    [InlineData(TipoMotivoDeDecisao.Classificacao)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental)]
    public async Task PropostaDevolvida_VoltaComOsAtos(TipoMotivoDeDecisao tipo)
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, tipo);
        Guid id = await cenario.AbrirAsync();

        await VotarSemMelhoraEDevolverAsync(cenario, id);

        PropostaDoJulgamento devolvida = (await cenario.LerAsync(id)).Propostas.Should().ContainSingle().Subject;
        devolvida.ItemMelhora.Should().BeFalse();
        devolvida.Votos.Where(voto => voto.LugarId == cenario.Integrante.Id).OrderBy(static voto => voto.NumeroNoLugar)
            .Select(static voto => voto.Sentido).Should().Equal(Desfavoravel, Favoravel);
        (devolvida.Votacao!.SentidoApurado, devolvida.Votacao.Favoraveis, devolvida.Votacao.Desfavoraveis, devolvida.Votacao.Ausentes)
            .Should().Be((Favoravel, 2, 0, 1));
        devolvida.Devolucao!.Justificativa.ParaBytes().Should().Equal(CenarioDoJulgamentoEmCurso.JustificativaCifrada.ParaBytes());
    }

    [Theory(DisplayName = "Depois de devolvida a primeira proposta, a segunda é votada e decidida, e o julgamento volta com a decisão")]
    [InlineData(TipoMotivoDeDecisao.Classificacao)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental)]
    public async Task JulgamentoDecidido_VoltaComADecisao(TipoMotivoDeDecisao tipo)
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, tipo);
        Guid id = await cenario.AbrirAsync();
        await VotarSemMelhoraEDevolverAsync(cenario, id);

        await DecidirAsync(cenario, id);

        JulgamentoDeRecurso lido = await cenario.LerAsync(id);
        (lido.Decisao!.Sentido, lido.Decisao.MotivoId).Should().Be((Favoravel, cenario.Motivo.Id));
        lido.Decisao.PropostaId.Should().Be(lido.PropostaAtual!.Id);
        (lido.PropostaAtual.Numero, lido.PropostaAtual.ItemMelhora, lido.Recursos.Count).Should().Be((2, true, 1));
    }

    [Theory(DisplayName = "O julgamento seguinte se grava ligado ao decidido, e só um segue cada julgamento")]
    [InlineData(TipoMotivoDeDecisao.Classificacao)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental)]
    public async Task JulgamentoSeguinte_GravaUmSo(TipoMotivoDeDecisao tipo)
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, tipo);
        Guid id = await cenario.AbrirAsync();
        await DecidirAsync(cenario, id);
        JulgamentoDeRecurso decidido = await cenario.LerAsync(id);
        JulgamentoDeRecurso seguinte = decidido.AbrirSeguinte(decidido.AbertoEm);
        cenario.Encaminhar(seguinte);

        await cenario.AdicionarAsync(seguinte);

        (await cenario.LerAsync(seguinte.Id)).AnteriorId.Should().Be(id);
        await CenarioDoJulgamentoEmCurso.ExigirChaveRepetidaAsync(
            () => cenario.AdicionarAsync(decidido.AbrirSeguinte(decidido.AbertoEm)), IJulgamentosDeRecurso.ChaveDoJulgamentoAnterior);
    }

    [Fact(DisplayName = "As notas da proposta voltam do banco como foram informadas")]
    public async Task PropostaComNotas_VoltaComElas()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.Classificacao);
        Guid id = await cenario.AbrirAsync();

        await cenario.PraticarAsync(id, julgamento => cenario.Propor(julgamento, itemMelhora: true,
            new("2025", "MATEMATICA", 731.5m, SituacaoDaProvaNoEnem.Presente), new("2025", "REDACAO", 0, SituacaoDaProvaNoEnem.Ausente)));

        (await cenario.LerAsync(id)).PropostaAtual!.Notas.Select(nota => (nota.EdicaoCodigo, nota.AreaCodigo, nota.Nota, nota.Situacao))
            .Should().BeEquivalentTo(new[]
            {
                ("2025", "MATEMATICA", 731.5m, SituacaoDaProvaNoEnem.Presente),
                ("2025", "REDACAO", 0m, SituacaoDaProvaNoEnem.Ausente),
            });
    }

    [Fact(DisplayName = "O julgamento de outro processo não é encontrado")]
    public async Task OutroProcesso_NaoEncontra()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.Classificacao);
        Guid id = await cenario.AbrirAsync();
        await using UniPlusDbContext contexto = cenario.CriarContexto();

        (await cenario.Repositorio(contexto).ObterAsync(Guid.CreateVersion7(), id)).Should().BeNull();
    }

    private static async Task VotarSemMelhoraEDevolverAsync(CenarioDoJulgamentoEmCurso cenario, Guid id)
    {
        await cenario.PraticarAsync(id, julgamento => cenario.Propor(julgamento, itemMelhora: false));
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Presidencia, Favoravel));
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Integrante, Desfavoravel));
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Integrante, Favoravel));
        await cenario.PraticarAsync(id, cenario.Encerrar);
        await cenario.PraticarAsync(id, cenario.Devolver);
    }

    private static async Task DecidirAsync(CenarioDoJulgamentoEmCurso cenario, Guid id)
    {
        await cenario.PraticarAsync(id, julgamento => cenario.Propor(julgamento, itemMelhora: true));
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Presidencia, Favoravel));
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Integrante, Favoravel));
        await cenario.PraticarAsync(id, cenario.Encerrar);
        await cenario.PraticarAsync(id, cenario.Decidir);
    }
}

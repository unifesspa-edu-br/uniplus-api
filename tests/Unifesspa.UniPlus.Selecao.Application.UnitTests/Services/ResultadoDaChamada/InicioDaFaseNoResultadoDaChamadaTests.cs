namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDoResultadoDaChamada;

public sealed class InicioDaFaseNoResultadoDaChamadaTests
{
    [Fact]
    public async Task Obter_CronogramaRetificado_MostraInicioVigenteEPrazoDaVersaoDaChamada()
    {
        CenarioDoResultadoDaChamada cenario = new();
        FaseCronograma original = FaseDeHabilitacao();
        ChamadaPublicadaView chamada = cenario.Chamar(cenario.Publicar(new(original)));
        Guid produtoId = original.Produtos.Single().Id;
        ConferenciaDoResultadoPreliminarDto antes = await Obter(cenario, original, chamada, produtoId);
        DateTimeOffset novoInicio = Publicacao.AddDays(10);
        FaseCronograma retificada = ComInicio(FaseDeHabilitacao(original.TipoFaseOrigemId), novoInicio);
        cenario.Publicar(new(retificada) { VigenteAPartirDe = Publicacao.AddDays(1), FimDoCalendario = new(2026, 3, 9) });

        ConferenciaDoResultadoPreliminarDto depois = await Obter(cenario, retificada, chamada, produtoId);

        antes.PrazoPrevisto.Should().NotBeNull();
        depois.InicioDaFase.Should().Be(novoInicio);
        depois.PrazoPrevisto.Should().Be(antes.PrazoPrevisto);
    }

    private static async Task<ConferenciaDoResultadoPreliminarDto> Obter(
        CenarioDoResultadoDaChamada cenario, FaseCronograma fase, ChamadaPublicadaView chamada, Guid produtoId) =>
        (await cenario.Conferencia().ObterAsync(new(cenario.ProcessoId, fase.Id, chamada.ChamadaId, produtoId), CancellationToken.None)).Value!;

    private static FaseCronograma ComInicio(FaseCronograma fase, DateTimeOffset inicio) => FaseCronograma.Reidratar(
        fase.Chave, fase.Id,
        OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas,
            fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao).ComChamadas(true),
        new DecisoesDeCronogramaDaFase(fase.Ordem, inicio, fase.Fim, fase.UnidadeResponsavel),
        new PublicacoesDaFase([.. fase.Produtos], fase.RegraRecurso), [.. fase.BancasRequeridas]);
}

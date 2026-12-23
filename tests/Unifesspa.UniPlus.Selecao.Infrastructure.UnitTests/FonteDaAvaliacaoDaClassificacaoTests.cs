namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class FonteDaAvaliacaoDaClassificacaoTests
{
    private static readonly Guid Versao = Guid.CreateVersion7();
    private static readonly Guid Fase = Guid.CreateVersion7();
    private static readonly Guid Etapa = Guid.CreateVersion7();
    private static readonly DateTimeOffset InicioDaFase = new(2027, 1, 25, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset InicioDaEtapa = InicioDaFase.AddDays(1);

    [Fact(DisplayName = "O parecer dado antes do início da fase não conta, e o dado no início ou depois conta")]
    public void APartirDoInicio_ParecerDaFase_ContaDesdeOInicio()
    {
        string item = $"fase:{Fase:D}|RESULTADO_CLASSIFICACAO|PRELIMINAR";

        Lugares(InicioDaFase, null, (item, InicioDaFase.AddDays(-3)), (item, InicioDaFase), (item, InicioDaFase.AddHours(2)))
            .Should().Equal(new AvaliacaoIniciadaNoLugar(LugarDaDecisao.DaFase(Fase), InicioDaFase), new AvaliacaoIniciadaNoLugar(LugarDaDecisao.DaFase(Fase), InicioDaFase.AddHours(2)));
    }

    [Fact(DisplayName = "Na etapa, vale o mais tardio entre o início da fase e o da etapa")]
    public void APartirDoInicio_ParecerDaEtapa_ContaDesdeOMaisTardio()
    {
        string item = $"etapa:{Etapa:D}|RESULTADO_CLASSIFICACAO|-";

        Lugares(InicioDaFase, InicioDaEtapa, (item, InicioDaFase), (item, InicioDaEtapa)).Should().Equal(new AvaliacaoIniciadaNoLugar(LugarDaDecisao.DaEtapa(Etapa), InicioDaEtapa));
        Lugares(InicioDaEtapa, InicioDaFase, (item, InicioDaFase), (item, InicioDaEtapa)).Should().ContainSingle().Which.Instante.Should().Be(InicioDaEtapa);
        Lugares(InicioDaFase, null, (item, InicioDaFase)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Sem início declarado, todo parecer conta; o de item sem fase nem etapa nunca conta")]
    public void APartirDoInicio_SemInicioOuSemLugar_ContaSoOQueTemLugar() =>
        Lugares(null, null, ($"fase:{Fase:D}|RESULTADO_CLASSIFICACAO|-", InicioDaFase), ("sem-lugar", InicioDaFase))
            .Should().Equal(new AvaliacaoIniciadaNoLugar(LugarDaDecisao.DaFase(Fase), InicioDaFase));

    [Fact(DisplayName = "Dois atos da banca no mesmo lugar e instante contam uma vez")]
    public void APartirDoInicio_DoisAtosNoMesmoInstante_ContaUmaVez()
    {
        string item = $"fase:{Fase:D}|RESULTADO_CLASSIFICACAO|PRELIMINAR";

        Lugares(InicioDaFase, null, (item, InicioDaFase), (item, InicioDaFase)).Should().ContainSingle();
    }

    private static IReadOnlyList<AvaliacaoIniciadaNoLugar> Lugares(
        DateTimeOffset? daFase, DateTimeOffset? daEtapa, params (string Item, DateTimeOffset Instante)[] pareceres)
    {
        FaseDaVersaoPublicada fase = new()
        {
            Id = Guid.CreateVersion7(),
            TipoFaseOrigemId = Fase,
            Codigo = "CLASSIFICACAO",
            TipoFaseNome = "Classificação",
            Periodo = new(daFase, null),
            Posicao = new(1, false),
            Etapas = [new(Etapa, "Nota do ENEM", new(daEtapa, null))],
        };
        return FonteDaAvaliacaoDaClassificacao.APartirDoInicio(
            pareceres.Select(static p => new AtoDaBancaNoInstante(p.Item, Versao, p.Instante)),
            new Dictionary<Guid, IReadOnlyList<FaseDaVersaoPublicada>> { [Versao] = [fase] });
    }
}

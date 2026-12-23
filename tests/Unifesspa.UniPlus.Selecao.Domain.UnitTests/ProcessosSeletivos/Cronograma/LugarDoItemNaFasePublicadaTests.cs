namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma.VersoesPublicadasDeTeste;

/// <summary>A que fase publicada pertence o item que o ato guarda pela chave: a que o declara ou a que contém a etapa que o declara.</summary>
public sealed class LugarDoItemNaFasePublicadaTests
{
    private static readonly EtapaDaVersaoPublicada Etapa = new(Guid.CreateVersion7(), "Análise documental", new(null, null));
    private static readonly FaseDaVersaoPublicada Fase = UmaFaseComPeriodo(null, null) with { Etapas = [Etapa] };
    private static readonly FaseDaVersaoPublicada OutraFase = UmaFaseComPeriodo(null, null);

    [Fact(DisplayName = "O item da fase é da fase de mesma origem, ainda que o identificador dela mude de uma versão para outra")]
    public void ItemDaFase_PelaOrigem()
    {
        string item = IdentidadeDoItemDoEdital.DaFase(Fase.TipoFaseOrigemId, "RESULTADO", PapelDaPublicacaoPrevista.Preliminar).Chave;

        (Fase with { Id = Guid.CreateVersion7() }).ContemOLugarDe(item).Should().BeTrue();
        OutraFase.ContemOLugarDe(item).Should().BeFalse();
    }

    [Fact(DisplayName = "O item da etapa é da fase que contém a etapa, e de nenhuma quando a etapa saiu da versão")]
    public void ItemDaEtapa_PelaFaseQueAContem()
    {
        string item = $"etapa:{Etapa.Id:D}|RESULTADO|-";

        Fase.ContemOLugarDe(item).Should().BeTrue();
        OutraFase.ContemOLugarDe(item).Should().BeFalse();
        (Fase with { Etapas = [] }).ContemOLugarDe(item).Should().BeFalse();
    }

    [Fact(DisplayName = "A chave fora da forma gravada não é de fase alguma")]
    public void ChaveForaDaForma_NaoEDaFase() =>
        Fase.ContemOLugarDe($"{Fase.TipoFaseOrigemId:D}|RESULTADO|-").Should().BeFalse();
}

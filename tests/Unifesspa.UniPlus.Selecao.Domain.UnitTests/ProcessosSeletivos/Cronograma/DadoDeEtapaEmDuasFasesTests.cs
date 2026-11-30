namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma.VersoesPublicadasDeTeste;

/// <summary>
/// A etapa se liga à fase pelo código dela, e duas fases da mesma versão podem conter a mesma etapa: o dado da etapa inicia
/// cada fase que a contém, e nunca só a primeira.
/// </summary>
public sealed class DadoDeEtapaEmDuasFasesTests
{
    public enum TipoDeDado
    {
        AtoDaEtapa,
        ImportacaoDeNotas,
        EnvioAoInep,
        AvaliacaoNaEtapa,
    }

    [Theory(DisplayName = "O dado da etapa inicia as duas fases da mesma versão que a contêm")]
    [InlineData(TipoDeDado.AtoDaEtapa)]
    [InlineData(TipoDeDado.ImportacaoDeNotas)]
    [InlineData(TipoDeDado.EnvioAoInep)]
    [InlineData(TipoDeDado.AvaliacaoNaEtapa)]
    public void DadoDaEtapa_IniciaAsDuasFases(TipoDeDado tipo)
    {
        EtapaDaVersaoPublicada etapa = UmaEtapa();
        FaseDaVersaoPublicada primeira = UmaFase(etapas: [etapa]);
        FaseDaVersaoPublicada segunda = UmaFase(etapas: [etapa]);
        FasesDaVersaoPublicada versao = new(Guid.CreateVersion7(), Vigencia, null, [primeira, segunda]);
        InicioDasFases inicio = Inicio([versao], DadoDoTipo(tipo, etapa.Id, versao.VersaoId));

        inicio.FasesIniciadas(Abertura.AddDays(1)).Should().BeEquivalentTo([primeira.TipoFaseOrigemId, segunda.TipoFaseOrigemId]);
        inicio.PrimeirosDados(Abertura.AddDays(1)).Should().HaveCount(2);
        inicio.FasesProdutoras(Abertura.AddDays(1)).Should().BeEmpty();
    }

    private static DadosDoInicioDasFases DadoDoTipo(TipoDeDado tipo, Guid etapaId, Guid versaoId) => tipo switch
    {
        TipoDeDado.AtoDaEtapa => SemDados with { Atos = [AtoDaEtapa(etapaId, Abertura)] },
        TipoDeDado.ImportacaoDeNotas => SemDados with { Importacoes = [new ImportacaoDeNotasNaEtapa(etapaId, versaoId, Abertura)] },
        TipoDeDado.EnvioAoInep => SemDados with { EnviosAoInep = [new EnvioAoInepDaEtapa(etapaId, Abertura)] },
        _ => SemDados with { AvaliacoesIniciadas = [new AvaliacaoIniciadaNoLugar(LugarDaDecisao.DaEtapa(etapaId), Abertura)] },
    };
}

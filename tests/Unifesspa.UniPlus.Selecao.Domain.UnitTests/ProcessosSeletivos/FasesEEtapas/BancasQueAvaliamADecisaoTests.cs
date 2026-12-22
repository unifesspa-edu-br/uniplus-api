namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.RecursosParaQuemJulga;

public sealed class BancasQueAvaliamADecisaoTests
{
    private const string Fase = "CLASSIFICACAO";

    private readonly TipoDeBancaCopiado[] _competentes = [Competente(), Competente(), Competente(), Competente()];

    [Fact(DisplayName = "Saem só as bancas que avaliam o tipo de decisão, as da fase antes das de suas etapas, na ordem declarada")]
    public void Da_BancasNaFaseENasEtapas_DevolveSoAsCompetentesNaOrdem()
    {
        ModeloDeFase fase = new(Fase, 1)
        {
            Bancas = [NaFase(_competentes[0]), NaFase(DeOutraDecisao()), NaFase(SemAvaliarOMerito()), NaFase(_competentes[1])],
        };

        IEnumerable<Guid> bancas = BancasQueAvaliamADecisao.Da(Fases(fase).Fases[0], EtapasDaFaseEDeOutra(), TipoMotivoDeDecisao.Classificacao)
            .Select(static banca => banca.Tipo.OrigemId);

        bancas.Should().Equal(_competentes.Select(static tipo => tipo.OrigemId));
    }

    private EtapasDoProcesso EtapasDaFaseEDeOutra() => Etapas(
        EtapaNaFase(Fase) with { Bancas = [NaEtapa(DeOutraDecisao()), NaEtapa(_competentes[2]), NaEtapa(SemAvaliarOMerito())] },
        EtapaNaFase("OUTRA_FASE") with { Bancas = [NaEtapa(Competente())] },
        EtapaNaFase(Fase) with { Bancas = [NaEtapa(_competentes[3])] });

    private static TipoDeBancaCopiado Competente() => Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.Classificacao);

    private static TipoDeBancaCopiado DeOutraDecisao() => Avaliadora(TipoDeBanca.Entrevista, false, TipoMotivoDeDecisao.NotaDaEtapa);

    private static TipoDeBancaCopiado SemAvaliarOMerito() => new(Guid.CreateVersion7(), TipoDeBanca.AnaliseDeRecursos,
        TipoDeBanca.AnaliseDeRecursos.Rotulo(), PapelDaBanca.JulgaAPrimeiraInstancia, false, false, [TipoMotivoDeDecisao.Classificacao]);
}

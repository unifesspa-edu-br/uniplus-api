namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ReferenciaTemporalDaFaseLidaTests
{
    [Fact]
    public void Ler_FaseCitadaPorChave_ResolveIdentidade()
    {
        FaseNoDocumento primeira = Fase(0, "inscricao") with { ReferenciaTemporalDosDados = new("FIM_FASE", null, "resultado") };
        IdentificacaoECronogramaLidos lidos = Ler(Documento(primeira, Fase(1, "resultado", "RESULTADO")));
        lidos.Cronograma.CronogramaFases[0].ReferenciaTemporalDosDados!.FaseId
            .Should().Be(lidos.Cronograma.CronogramaFases[1].Id);
        lidos.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_FaseInexistenteEDataIncoerente_AcumulaPonteiros()
    {
        FaseNoDocumento fase = Fase(0, "inscricao") with { ReferenciaTemporalDosDados = new("FIM_FASE", "2027-03-01", "ausente") };
        IdentificacaoECronogramaLidos lidos = Ler(Documento(fase));
        PartesRecusadas(lidos).Should().Contain(
        [
            ("/cronograma/fases/0/referenciaTemporalDosDados/faseChave", "ProcessoSeletivo.ReferenciaTemporalFatosFaseInexistente"),
            ("/cronograma/fases/0/referenciaTemporalDosDados/data", "ReferenciaTemporalFatos.DataIncoerenteComTipo"),
        ]);
    }
}

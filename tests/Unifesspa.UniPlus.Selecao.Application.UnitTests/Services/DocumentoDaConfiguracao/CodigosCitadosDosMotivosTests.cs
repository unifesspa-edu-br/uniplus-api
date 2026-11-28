namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>Os motivos que o documento cita saem em pares de código e tipo de decisão, sem repetição e sem o motivo que não tem um dos dois.</summary>
public sealed class CodigosCitadosDosMotivosTests
{
    private static readonly IdentificacaoNoDocumento SemIdentificacao = new(null, null, null, null, null, null, null);

    private static DeclaracoesDoDocumento Documento(params MotivoNoDocumento[] motivos) =>
        new(SemIdentificacao, []) { MotivosDeDecisao = motivos };

    [Fact(DisplayName = "O mesmo motivo escolhido em dois lugares é citado uma vez só, na ordem em que aparece")]
    public void MesmoMotivoEmDoisLugares_ECitadoUmaVez()
    {
        CodigosCitadosPorCadastro codigos = CodigosCitadosNoDocumento.Em(Documento(
            new(0, "inscricao", null, "ISENCAO_DA_TAXA", "DOCUMENTO_LEGIVEL", null),
            new(1, null, "prova_objetiva", "ISENCAO_DA_TAXA", "DOCUMENTO_LEGIVEL", null),
            new(2, "inscricao", null, "ANALISE_DOCUMENTAL", "DOCUMENTO_LEGIVEL", null)));

        codigos.Motivos.Should().Equal(("DOCUMENTO_LEGIVEL", "ISENCAO_DA_TAXA"), ("DOCUMENTO_LEGIVEL", "ANALISE_DOCUMENTAL"));
    }

    [Fact(DisplayName = "O motivo sem tipo de decisão ou sem código não é citado")]
    public void MotivoIncompleto_NaoECitado() =>
        CodigosCitadosNoDocumento.Em(Documento(
            new(0, "inscricao", null, null, "DOCUMENTO_LEGIVEL", null),
            new(1, "inscricao", null, "ISENCAO_DA_TAXA", null, null))).Motivos.Should().BeEmpty();

    [Fact(DisplayName = "O documento sem motivo não cita código de motivo")]
    public void SemMotivos_NaoCita() => CodigosCitadosNoDocumento.Em(Documento()).Motivos.Should().BeEmpty();
}

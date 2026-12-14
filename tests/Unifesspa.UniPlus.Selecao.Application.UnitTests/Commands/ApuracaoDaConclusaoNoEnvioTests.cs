namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

public sealed class ApuracaoDaConclusaoNoEnvioTests
{
    private static readonly CodigoDoFormulario Primeiro = CodigoDoFormulario.Criar("PRIMEIRO").Value!;
    private static readonly CodigoDoFormulario Segundo = CodigoDoFormulario.Criar("SEGUNDO").Value!;
    private static readonly DateTimeOffset Instante = DateTimeOffset.UnixEpoch;

    [Fact]
    public void CumpreAFaseComEsteEnvio_NenhumEnvioAnterior_Conclui() =>
        ApuracaoDaConclusaoNoEnvio.CumpreAFaseComEsteEnvio([Primeiro, Segundo], []).Should().BeTrue();

    [Fact]
    public void CumpreAFaseComEsteEnvio_UmDosFormulariosJaEnviado_Conclui() =>
        ApuracaoDaConclusaoNoEnvio.CumpreAFaseComEsteEnvio([Primeiro, Segundo],
            [new EnvioDeFormulario("PRIMEIRO", "inscricao", Guid.NewGuid(), Instante)]).Should().BeTrue();

    [Fact]
    public void CumpreAFaseComEsteEnvio_SemObrigatorios_NaoConclui() =>
        ApuracaoDaConclusaoNoEnvio.CumpreAFaseComEsteEnvio([], []).Should().BeFalse();

    [Fact]
    public void CumpreAFaseComEsteEnvio_TudoJaEnviado_NaoConcluiNovamente() =>
        ApuracaoDaConclusaoNoEnvio.CumpreAFaseComEsteEnvio([Primeiro],
            [new EnvioDeFormulario("PRIMEIRO", "inscricao", Guid.NewGuid(), Instante)]).Should().BeFalse();
}

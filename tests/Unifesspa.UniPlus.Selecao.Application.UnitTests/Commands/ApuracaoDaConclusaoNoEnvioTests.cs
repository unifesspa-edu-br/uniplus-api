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
    public void CumpridaComNovoEnvio_ObrigatorioFaltante_NaoConclui() =>
        ApuracaoDaConclusaoNoEnvio.CumpridaComNovoEnvio("inscricao", [Primeiro, Segundo], [Primeiro], []).Should().BeFalse();

    [Fact]
    public void CumpridaComNovoEnvio_EnvioAnteriorEPreparado_Conclui() =>
        ApuracaoDaConclusaoNoEnvio.CumpridaComNovoEnvio("inscricao", [Primeiro, Segundo], [Segundo],
            [new EnvioDeFormulario("PRIMEIRO", "inscricao", Guid.NewGuid(), Instante)]).Should().BeTrue();

    [Fact]
    public void CumpridaComNovoEnvio_SemObrigatorios_NaoConclui() =>
        ApuracaoDaConclusaoNoEnvio.CumpridaComNovoEnvio("inscricao", [], [], []).Should().BeFalse();

    [Fact]
    public void CumpridaComNovoEnvio_SegundaTentativa_NaoConcluiNovamente() =>
        ApuracaoDaConclusaoNoEnvio.CumpridaComNovoEnvio("inscricao", [Primeiro], [Primeiro],
            [new EnvioDeFormulario("PRIMEIRO", "inscricao", Guid.NewGuid(), Instante)]).Should().BeFalse();
}

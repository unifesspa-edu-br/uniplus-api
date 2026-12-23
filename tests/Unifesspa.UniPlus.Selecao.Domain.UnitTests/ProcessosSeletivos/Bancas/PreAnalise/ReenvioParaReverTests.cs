namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.PreAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

public sealed class ReenvioParaReverTests
{
    private const string SemReenvio = PreAnaliseErrorCodes.SemReenvioParaRever;
    private const string Encerrado = PreAnaliseErrorCodes.PrazoEncerrado;

    public static TheoryData<FormularioConferido[], string[]> Casos => new()
    {
        { [new(EnviadoDepois: true, PrazoAberto: true), new(EnviadoDepois: false, PrazoAberto: false)], [] },
        { [new(EnviadoDepois: false, PrazoAberto: true)], [SemReenvio] },
        { [new(EnviadoDepois: false, PrazoAberto: false)], [SemReenvio, Encerrado] },
        // O envio novo é do formulário encerrado: o prazo aberto de outro não serve.
        { [new(EnviadoDepois: true, PrazoAberto: false), new(EnviadoDepois: false, PrazoAberto: true)], [Encerrado] },
        { [], [SemReenvio, Encerrado] },
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public void Recusas_SoLibera_ComEnvioNovoEmFormularioAberto(FormularioConferido[] formularios, string[] esperadas) =>
        ReenvioParaRever.Recusas(formularios).Select(static recusa => recusa.Code).Should().Equal(esperadas);
}

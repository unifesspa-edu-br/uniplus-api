namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

/// <summary>
/// A rota da fase só alcança o que foi enviado para ela; a da unidade dona alcança o que não é de fase e o das fases que ela
/// conduz na versão publicada vigente. O que fica fora do alcance recebe a recusa do documento inexistente.
/// </summary>
public sealed class AlcanceDosDocumentosAPublicarTests
{
    private readonly CenarioDoDocumentoAPublicar _cenario = new CenarioDoDocumentoAPublicar().ComProcessoPublicadoComoDono();
    private readonly Guid _faseId = Guid.CreateVersion7();

    [Fact(DisplayName = "A rota da fase alcança só o arquivo enviado para ela, sem ler a versão publicada")]
    public async Task RotaDaFase_SoOArquivoDela()
    {
        AlcanceDaRota alcance = await DaRotaAsync(_faseId);

        alcance.Alcanca(DaFase(_faseId)).Should().BeTrue();
        alcance.Alcanca(SemFase()).Should().BeFalse();
        alcance.Alcanca(DaFase(Guid.CreateVersion7())).Should().BeFalse();
        await _cenario.Fases.DidNotReceiveWithAnyArgs().DoProcessoAsync(default, default);
    }

    [Fact(DisplayName = "A unidade dona alcança o arquivo sem fase e o da fase que ela conduz")]
    public async Task RotaDaDona_SemFaseEFaseDela()
    {
        _cenario.ComFasesPublicadas(Fase(_faseId, _cenario.UnidadeDona));

        AlcanceDaRota alcance = await DaRotaAsync(faseDaRota: null);

        alcance.Alcanca(SemFase()).Should().BeTrue();
        alcance.Alcanca(DaFase(_faseId)).Should().BeTrue();
    }

    [Fact(DisplayName = "A unidade dona não alcança o arquivo de fase de outra unidade, sem unidade ou fora da versão vigente")]
    public async Task RotaDaDona_FaseAlheia()
    {
        Guid semUnidade = Guid.CreateVersion7();
        _cenario.ComFasesPublicadas(Fase(_faseId, Guid.CreateVersion7()), Fase(semUnidade, null));

        AlcanceDaRota alcance = await DaRotaAsync(faseDaRota: null);

        foreach (Guid fase in new[] { _faseId, semUnidade, Guid.CreateVersion7() })
        {
            alcance.Alcanca(DaFase(fase)).Should().BeFalse();
        }
    }

    [Fact(DisplayName = "Antes da primeira publicação a unidade dona alcança só o arquivo sem fase")]
    public async Task RotaDaDona_SemVersaoPublicada()
    {
        AlcanceDaRota alcance = await DaRotaAsync(faseDaRota: null);

        alcance.Alcanca(SemFase()).Should().BeTrue();
        alcance.Alcanca(DaFase(_faseId)).Should().BeFalse();
    }

    [Fact(DisplayName = "A rota da unidade dona não alcança o anexo do resultado gerado pelo sistema, mesmo sem fase e do processo")]
    public async Task RotaDaDona_AnexoDoResultado_FicaFora()
    {
        AlcanceDaRota alcance = await DaRotaAsync(faseDaRota: null);
        DocumentoAPublicar gerado = CenarioDoDocumentoAPublicar.AnexoDoResultado(_cenario.ProcessoId);

        alcance.Alcanca(gerado).Should().BeFalse();
        alcance.Conferir(gerado).Error.Should().Be(alcance.Conferir(null).Error);
    }

    [Fact(DisplayName = "O documento de outro processo e o ausente têm a mesma recusa do inexistente")]
    public async Task Conferir_AlheioOuAusente_RecusaComoInexistente()
    {
        AlcanceDaRota alcance = await DaRotaAsync(faseDaRota: null);
        DocumentoAPublicar deOutroProcesso = CenarioDoDocumentoAPublicar.Pendente(Guid.CreateVersion7());
        DocumentoAPublicar dele = SemFase();

        alcance.Conferir(dele).Value.Should().BeSameAs(dele);
        alcance.Conferir(deOutroProcesso).Error.Should().Be(alcance.Conferir(null).Error);
        alcance.Conferir(null).Error!.Code.Should().Be(DocumentoAPublicarErrorCodes.NaoEncontrado);
    }

    [Fact(DisplayName = "Sem rascunho nem processo, o alcance diz que o processo não existe")]
    public async Task ProcessoInexistente()
    {
        _cenario.Donos.DoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns((Guid?)null);

        (await DaRotaAsync(faseDaRota: null)).ProcessoExiste.Should().BeFalse();
    }

    private Task<AlcanceDaRota> DaRotaAsync(Guid? faseDaRota) =>
        _cenario.Alcances.DaRotaAsync(_cenario.ProcessoId, faseDaRota, CancellationToken.None);

    private DocumentoAPublicar SemFase() => CenarioDoDocumentoAPublicar.Pendente(_cenario.ProcessoId);

    private DocumentoAPublicar DaFase(Guid faseId) => CenarioDoDocumentoAPublicar.PendenteDaFase(_cenario.ProcessoId, faseId);

    private static FaseDaVersaoPublicada Fase(Guid faseId, Guid? unidade) => CenarioDoDocumentoAPublicar.Fase(faseId, unidade);
}

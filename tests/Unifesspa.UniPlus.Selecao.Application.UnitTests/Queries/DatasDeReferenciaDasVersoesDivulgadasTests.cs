namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

/// <summary>
/// A data de referência do dado calculado que a inscrição enviada ainda não gravou (ADR-0181): a da primeira versão divulgada,
/// desde a fixada na inscrição e até a que rege o ato, que traz o dado.
/// </summary>
public sealed class DatasDeReferenciaDasVersoesDivulgadasTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly List<VersaoConfiguracao> _versoes = [];

    public DatasDeReferenciaDasVersoesDivulgadasTests()
    {
        _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        _processos.ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_ => (IReadOnlyList<VersaoConfiguracao>)[.. _versoes]);
    }

    [Fact(DisplayName = "Vale a data da primeira versão, desde a fixada, que traz o dado; a retificação seguinte que muda a data não a troca")]
    public async Task ParaAInscricaoFixadaEm_VersaoQueIntroduziuODado_TrazADataDela()
    {
        VersaoConfiguracao fixada = Versao();
        Versao(new DateOnly(2026, 11, 1));
        Versao(new DateOnly(2026, 12, 1));

        (await LerAsync(3)).ParaAInscricaoFixadaEm(fixada.Id).Value!.Should().Equal(Data(new DateOnly(2026, 11, 1)));
    }

    [Fact(DisplayName = "A versão posterior à que rege o ato não conta")]
    public async Task ParaAInscricaoFixadaEm_VersaoDepoisDaQueRege_NaoConta()
    {
        VersaoConfiguracao fixada = Versao();
        Versao(new DateOnly(2026, 11, 1));

        (await LerAsync(1)).ParaAInscricaoFixadaEm(fixada.Id).Value!.Should().BeEmpty();
    }

    [Fact(DisplayName = "A versão que não se lê recusa só a inscrição fixada nela ou antes, e a anterior à fixada nem é lida")]
    public async Task ParaAInscricaoFixadaEm_VersaoAnteriorIlegivel_NaoRecusaQuemFixouDepois()
    {
        VersaoConfiguracao ilegivel = Versao();
        VersaoConfiguracao fixada = Versao(new DateOnly(2026, 11, 1));
        _codecs.Reidratar(ilegivel).Returns(Result<EnvelopeReidratado>.Failure(new DomainError(ErrosCodecEnvelope.EnvelopeMalformado, "Chave ausente.")));
        DatasIntroduzidasPelasVersoes datas = await LerAsync(2);

        datas.ParaAInscricaoFixadaEm(fixada.Id).Value!.Should().Equal(Data(new DateOnly(2026, 11, 1)));
        _codecs.DidNotReceive().Reidratar(ilegivel);
        datas.ParaAInscricaoFixadaEm(ilegivel.Id).Error!.Code.Should().Be(ErrosCodecEnvelope.EnvelopeMalformado);
    }

    private Task<DatasIntroduzidasPelasVersoes> LerAsync(int versaoQueRege) =>
        new DatasDeReferenciaDasVersoesDivulgadas(_processos, _codecs).LerAsync(_processoId, versaoQueRege, CancellationToken.None);

    private static DatasDeReferenciaDosDados.DataDoDado Data(DateOnly dia) => new("FAIXA_ETARIA", dia, null);

    private VersaoConfiguracao Versao(DateOnly? dataDaFaixaEtaria = null)
    {
        DocumentoCongelado documento = new([1], "0.0.22", "canonical-json/sha256@v1", new string('a', 64));
        VersaoConfiguracao versao = _versoes.Count == 0
            ? VersaoConfiguracao.Abrir(_processoId, documento, Guid.CreateVersion7(), "conta-1", Agora)
            : VersaoConfiguracao.Suceder(_versoes[^1], documento, Guid.CreateVersion7(), "conta-1", Agora.AddDays(_versoes.Count));
        _versoes.Add(versao);
        EnvelopeReidratado basico = ApoioDoFormularioApresentado.EnvelopeComDatas(dataDaFaixaEtaria is { } dia ? [Data(dia)] : []);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(basico));
        return versao;
    }
}

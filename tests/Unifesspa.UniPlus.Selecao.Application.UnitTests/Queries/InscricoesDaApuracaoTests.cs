namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class InscricoesDaApuracaoTests
{
    private readonly IInscricaoRepository _repositorio = Substitute.For<IInscricaoRepository>();
    private readonly Guid _processo = Guid.NewGuid();
    private readonly Guid _primeira = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private readonly Guid _segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");

    [Fact]
    public async Task Selecionar_SemIds_ListaAsEnviadasDasDuasPaginasEmOrdem()
    {
        _repositorio.ListarEnviadasDoProcessoAsync(_processo, null, null, 100, PaginationDirection.Next, new(false, false), CancellationToken.None)
            .Returns(((IReadOnlyList<ResumoDaInscricaoDoProcesso>)[Resumo(_segunda)], null, ("proxima", _segunda)));
        _repositorio.ListarEnviadasDoProcessoAsync(_processo, "proxima", _segunda, 100, PaginationDirection.Next, new(false, false), CancellationToken.None)
            .Returns(((IReadOnlyList<ResumoDaInscricaoDoProcesso>)[Resumo(_primeira)], null, null));

        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> resultado = await new InscricoesDaApuracao(_repositorio).SelecionarAsync(_processo, null, CancellationToken.None);

        resultado.Value!.Select(static resumo => resumo.Id).Should().Equal(_primeira, _segunda);
        await _repositorio.Received(1).ListarEnviadasDoProcessoAsync(_processo, "proxima", _segunda, 100, PaginationDirection.Next, new(false, false), CancellationToken.None);
    }

    [Fact]
    public async Task Selecionar_IdsRepetidos_RetornaIdsOrdenadosSemRepeticao()
    {
        Resumos(Resumo(_primeira), Resumo(_segunda));

        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> resultado = await new InscricoesDaApuracao(_repositorio).SelecionarAsync(_processo, [_segunda, _primeira, _segunda], CancellationToken.None);

        resultado.Value!.Select(static resumo => resumo.Id).Should().Equal(_primeira, _segunda);
    }

    [Fact]
    public async Task Selecionar_InscricaoDeOutroProcessoENaoEnviada_AcumulaRecusasPorPosicao()
    {
        Resumos(Resumo(_segunda) with { Situacao = SituacaoInscricao.Rascunho });

        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> resultado = await new InscricoesDaApuracao(_repositorio).SelecionarAsync(_processo, [_primeira, _segunda], CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("inscricaoIds[0]", AcessoAInscricao.NaoEncontradaNoProcesso.Code), ("inscricaoIds[1]", InscricaoErrorCodes.NaoEnviada));
    }

    [Fact]
    public async Task SelecionarComRecusas_ValidaEInexistente_RetornaAmbas()
    {
        Resumos(Resumo(_primeira));
        SelecaoDasInscricoes resultado = await new InscricoesDaApuracao(_repositorio)
            .SelecionarComRecusasAsync(_processo, [_primeira, _segunda], CancellationToken.None);
        resultado.Resumos.Should().ContainSingle().Which.Id.Should().Be(_primeira);
        resultado.Recusas.Should().ContainSingle();
    }

    [Fact(DisplayName = "A inscrição cancelada não entra na apuração, nem na lista inteira nem pelo identificador")]
    public async Task Selecionar_InscricaoCancelada_FicaForaDaApuracao()
    {
        ResumoDaInscricaoDoProcesso cancelada = Resumo(_segunda) with { Situacao = SituacaoInscricao.Cancelada };
        _repositorio.ListarEnviadasDoProcessoAsync(_processo, null, null, 100, PaginationDirection.Next, new(false, false), CancellationToken.None)
            .Returns(((IReadOnlyList<ResumoDaInscricaoDoProcesso>)[Resumo(_primeira), cancelada], null, null));
        Resumos(cancelada);
        InscricoesDaApuracao apuracao = new(_repositorio);

        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> inteira = await apuracao.SelecionarAsync(_processo, null, CancellationToken.None);
        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> porId = await apuracao.SelecionarAsync(_processo, [_segunda], CancellationToken.None);

        inteira.Value!.Select(static resumo => resumo.Id).Should().Equal(_primeira);
        porId.Errors.Select(static erro => erro.Error.Code).Should().Equal(InscricaoErrorCodes.NaoEnviada);
    }

    private void Resumos(params ResumoDaInscricaoDoProcesso[] resumos) =>
        _repositorio.ObterResumosAsync(_processo, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), CancellationToken.None).Returns(resumos);

    internal static ResumoDaInscricaoDoProcesso Resumo(Guid id) => new(id, null, SituacaoInscricao.Enviada, Guid.Empty, null, null, null, null, null);
}

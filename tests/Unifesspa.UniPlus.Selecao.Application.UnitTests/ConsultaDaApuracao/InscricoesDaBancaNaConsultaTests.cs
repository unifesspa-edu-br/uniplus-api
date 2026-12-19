namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class InscricoesDaBancaNaConsultaTests
{
    private readonly Guid _processo = Guid.NewGuid();
    private readonly Guid _primeira = Guid.NewGuid();
    private readonly Guid _segunda = Guid.NewGuid();
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();
    private readonly IComprovanteDaInscricaoRepository _comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();

    [Fact]
    public async Task ListarAsync_FiltroDeclarado_ExcluiOutraModalidade()
    {
        PrepararInscricoes();
        PrepararModalidades(new() { [_primeira] = new(["AC"], []), [_segunda] = new(["OUTRA"], []) });
        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> resultado = await Servico().ListarAsync(_processo, new(true, ["AC"]), CancellationToken.None);
        resultado.Value!.Select(static inscricao => inscricao.Id).Should().Equal(_primeira);
    }

    [Fact]
    public async Task ListarAsync_FiltroNaoDeclarado_IncluiTodas()
    {
        PrepararInscricoes();
        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> resultado = await Servico().ListarAsync(_processo, FiltroDeModalidades.Ausente, CancellationToken.None);
        resultado.Value!.Select(static inscricao => inscricao.Id).Should().BeEquivalentTo(new[] { _primeira, _segunda });
    }

    [Fact]
    public async Task ListarAsync_FiltroDeclarado_ExcluiInscricaoSemComprovante()
    {
        PrepararInscricoes();
        PrepararModalidades(new() { [_primeira] = new(["AC"], []) });
        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> resultado = await Servico().ListarAsync(_processo, new(true, ["AC"]), CancellationToken.None);
        resultado.Value!.Select(static inscricao => inscricao.Id).Should().Equal(_primeira);
    }

    private void PrepararInscricoes()
    {
        ResumoDaInscricaoDoProcesso[] resumos = [Resumo(_primeira), Resumo(_segunda)];
        _inscricoes.ListarEnviadasDoProcessoAsync(_processo, null, null, 100, PaginationDirection.Next, new(false, false), CancellationToken.None)
            .Returns(((IReadOnlyList<ResumoDaInscricaoDoProcesso>)resumos, null, null));
    }

    private void PrepararModalidades(Dictionary<Guid, CodigosDeModalidadeDaInscricao> modalidades) =>
        _comprovantes.ObterModalidadesDoComprovanteMaisRecenteAsync(Arg.Any<IReadOnlyCollection<Guid>>(), CancellationToken.None).Returns(modalidades);

    private InscricoesDaBancaNaConsulta Servico() => new(new(_inscricoes), new(_comprovantes));
    private static ResumoDaInscricaoDoProcesso Resumo(Guid id) => new(id, null, SituacaoInscricao.Enviada, Guid.Empty, null, null, null, null, null);
}

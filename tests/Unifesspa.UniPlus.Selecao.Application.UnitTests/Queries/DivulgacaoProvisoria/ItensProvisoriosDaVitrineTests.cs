namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.DivulgacaoProvisoria;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ItensProvisoriosDaVitrineTests
{
    [Theory]
    [InlineData(null, null, 2)]
    [InlineData("medicina", null, 1)]
    [InlineData("médicina", null, 1)]
    [InlineData("51/2026", null, 1)]
    [InlineData("psr", null, 1)]
    [InlineData("seletivo", null, 2)]
    [InlineData(null, "LB_PPI", 2)]
    [InlineData(null, "INEXISTENTE", 0)]
    public async Task Handle_ComBuscaOuModalidade_FiltraOsProvisorios(string? busca, string? modalidade, int quantidade)
    {
        FiltroDosCertamesPublicados filtro = new(Modalidade: modalidade, Busca: TermoDeBusca.Criar(busca).Value);
        ListarCertamesPublicadosResult resultado = await Consultar(filtro);
        resultado.Items.Should().HaveCount(quantidade);
        if (busca is "medicina" or "médicina" or "51/2026")
        {
            resultado.Items[0].Numero.Should().Be("51/2026");
        }
    }

    [Theory]
    [InlineData(SituacaoDoCertame.EmBreve, 2)]
    [InlineData(SituacaoDoCertame.InscricoesAbertas, 0)]
    [InlineData(SituacaoDoCertame.UltimosDias, 0)]
    [InlineData(SituacaoDoCertame.Encerradas, 0)]
    public async Task Handle_ComSituacao_FiltraOsProvisoriosEContaSemSituacao(SituacaoDoCertame situacao, int quantidade)
    {
        ListarCertamesPublicadosResult resultado = await Consultar(new FiltroDosCertamesPublicados(situacao), contar: true);
        resultado.Items.Should().HaveCount(quantidade);
        resultado.Contadores!.Value.EmBreve.Should().Be(7);
    }

    [Theory]
    [InlineData("2026-12-12T00:00:00-03:00")]
    [InlineData("2027-01-20T00:00:00-03:00")]
    public async Task Handle_EmQualquerData_MantemOrdemESituacao(string data)
    {
        ListarCertamesPublicadosResult resultado = await Consultar(new(), instante: DateTimeOffset.Parse(data, System.Globalization.CultureInfo.InvariantCulture));
        resultado.Items.Select(i => i.Numero).Should().Equal("50/2026", "51/2026");
        resultado.Items.Should().OnlyContain(i => i.Situacao == Unifesspa.UniPlus.Application.Abstractions.Respostas.CodigoComRotulo<SituacaoDoCertame>.De(SituacaoDoCertame.EmBreve));
        resultado.Contadores.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ComCursorEmPaginaVazia_NaoIncluiItensMasConta()
    {
        ListarCertamesPublicadosResult resultado = await Consultar(new(), contar: true, cursor: "chave");
        resultado.Items.Should().BeEmpty();
        resultado.Contadores!.Value.EmBreve.Should().Be(7);
    }

    private static async Task<ListarCertamesPublicadosResult> Consultar(
        FiltroDosCertamesPublicados filtro, bool contar = false, string? cursor = null, DateTimeOffset? instante = null)
    {
        ICertameDivulgadoRepository repositorio = Substitute.For<ICertameDivulgadoRepository>();
        repositorio.ListarVitrineAsync(Arg.Any<ConsultaDosCertamesPublicados>(), Arg.Any<string?>(), Arg.Any<Guid?>(),
            Arg.Any<int>(), Arg.Any<PaginationDirection>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaDaVitrine([], DateTimeOffset.UnixEpoch, null, null, contar ? new(5, 1, 2, 3) : null, "revisao"));
        ListarCertamesPublicadosQuery consulta = new(instante ?? DateTimeOffset.UnixEpoch, filtro, [], cursor, null, 1, PaginationDirection.Next, contar);
        return (await ListarCertamesPublicadosQueryHandler.Handle(consulta, repositorio, CancellationToken.None)).Value!;
    }
}

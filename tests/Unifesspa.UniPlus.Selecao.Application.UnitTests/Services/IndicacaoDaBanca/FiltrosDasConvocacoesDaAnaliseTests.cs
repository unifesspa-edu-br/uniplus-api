namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class FiltrosDasConvocacoesDaAnaliseTests
{
    private const string Ppi = "LB_PPI";
    private const string Pcd = "LI_PCD";
    private readonly CenarioDaIndicacao _cenario = new();
    private readonly BancaDaEtapa _banca;
    private readonly Guid _emBelem;
    private readonly Guid _pedagogia;

    public FiltrosDasConvocacoesDaAnaliseTests()
    {
        _emBelem = _cenario.OutraOferta("Medicina", "Belém");
        _pedagogia = _cenario.OutraOferta("Pedagogia", "Marabá");
        _banca = _cenario.Banca("a", TipoDeBanca.AnaliseDocumental, Ppi, Pcd);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, _banca));
    }

    [Fact(DisplayName = "Cada filtro restringe a relação e o total")]
    public async Task Listar_ComFiltro_RestringeALinhaEOTotal()
    {
        (ConvocacaoView comBanca, ConvocacaoView emBelem, ConvocacaoView semEnvio) = await TresPessoasAsync();

        await DeveTrazerAsync(new() { Situacao = "ENVIO_NAO_CONCLUIDO" }, semEnvio);
        await DeveTrazerAsync(new() { BancaId = _banca.Id }, comBanca);
        await DeveTrazerAsync(new() { Modalidade = Pcd }, emBelem);
        await DeveTrazerAsync(new() { Curso = "Medicina" }, comBanca, emBelem);
        await DeveTrazerAsync(new() { CidadeDoLocalDeOferta = "Marabá" }, comBanca, semEnvio);
        await DeveTrazerAsync(new() { Curso = "Medicina", CidadeDoLocalDeOferta = "Marabá" }, comBanca);
        await DeveTrazerAsync(new() { Curso = "  " }, comBanca, emBelem, semEnvio);
    }

    [Fact(DisplayName = "O valor que ninguém tem traz a relação vazia, sem recusa")]
    public async Task Listar_ValorQueNinguemTem_VemVazia()
    {
        await TresPessoasAsync();

        await DeveTrazerAsync(new() { Curso = "medicina" });
        await DeveTrazerAsync(new() { CidadeDoLocalDeOferta = "Xinguara" });
        await DeveTrazerAsync(new() { Modalidade = "OUTRA" });
        await DeveTrazerAsync(new() { BancaId = Guid.CreateVersion7() });
    }

    [Fact(DisplayName = "O curso de cada linha é o da versão do edital da chamada, e o filtro vale sobre ele")]
    public async Task Listar_CursoMudouDeNome_CadaLinhaNaSuaVersao()
    {
        ConvocacaoView antiga = _cenario.QueEnviou(Ppi);
        _cenario.RenomearOCurso("Medicina Veterinária");
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, _banca));
        _cenario.PublicarChamada();
        ConvocacaoView nova = _cenario.QueEnviou(Ppi);

        PaginaDeConvocacoesDaAnalise todas = (await _cenario.ListarAsync(_banca.Id)).Value!;

        todas.Itens.Select(static item => (item.ConvocacaoId, item.Curso))
            .Should().BeEquivalentTo([(antiga.Id, "Medicina"), (nova.Id, "Medicina Veterinária")]);
        await DeveTrazerAsync(new() { Curso = "Medicina" }, antiga);
    }

    [Theory(DisplayName = "A continuação de uma página não vale com outro filtro")]
    [InlineData("situacao")]
    [InlineData("banca")]
    [InlineData("modalidade")]
    [InlineData("curso")]
    [InlineData("cidade")]
    public async Task Listar_ContinuacaoComOutroFiltro_Recusa(string filtro)
    {
        _cenario.QueEnviou(Ppi);
        _cenario.QueEnviou(Ppi);
        PaginaDeConvocacoesDaAnalise primeira = (await _cenario.ListarAsync(_banca.Id, limite: 1)).Value!;

        Func<Task> comFiltro = () => _cenario.ListarAsync(_banca.Id, limite: 1, primeira.Proximo, filtros: Com(filtro));

        await comFiltro.Should().ThrowAsync<CursorAnchorMismatchException>();
    }

    // Medicina em Marabá, já com banca; Medicina em Belém, esperando; Pedagogia em Marabá, sem envio.
    private async Task<(ConvocacaoView ComBanca, ConvocacaoView EmBelem, ConvocacaoView SemEnvio)> TresPessoasAsync()
    {
        ConvocacaoView comBanca = _cenario.QueEnviou(Ppi);
        await _cenario.IndicarAsync(_banca.Id, _banca.Id, comBanca.Id);
        return (comBanca, _cenario.QueEnviou(Pcd, ofertaId: _emBelem), _cenario.Convocada(Ppi, ofertaId: _pedagogia));
    }

    private FiltrosPedidosDasConvocacoes Com(string filtro) => filtro switch
    {
        "situacao" => new() { Situacao = "ESPERA_INDICACAO" },
        "banca" => new() { BancaId = _banca.Id },
        "modalidade" => new() { Modalidade = Ppi },
        "curso" => new() { Curso = "Medicina" },
        _ => new() { CidadeDoLocalDeOferta = "Marabá" },
    };

    private async Task DeveTrazerAsync(FiltrosPedidosDasConvocacoes filtros, params ConvocacaoView[] esperadas)
    {
        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(_banca.Id, incluirTotal: true, filtros: filtros)).Value!;

        pagina.Itens.Select(static item => item.ConvocacaoId).Should().Equal(esperadas.Select(static item => item.Id).Order());
        pagina.Total.Should().Be(esperadas.Length);
    }
}

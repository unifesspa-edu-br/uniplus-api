namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ResumoDasConvocacoesDaAnaliseTests
{
    private const string Ppi = "LB_PPI";
    private const string Pcd = "LI_PCD";
    private readonly CenarioDaIndicacao _cenario = new();
    private readonly BancaDaEtapa _primeira;
    private readonly BancaDaEtapa _segunda;
    private readonly Guid _emBelem;

    public ResumoDasConvocacoesDaAnaliseTests()
    {
        _emBelem = _cenario.OutraOferta("Medicina", "Belém");
        _cenario.OutraOferta("Agronomia", "Marabá");
        _primeira = _cenario.Banca("a", TipoDeBanca.AnaliseDocumental, Ppi, Pcd);
        _segunda = _cenario.Banca("b", TipoDeBanca.AnaliseDocumental, Ppi, Pcd);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, _primeira, _segunda));
    }

    [Fact(DisplayName = "O resumo conta cada situação, inclusive as sem ninguém, sem ler quem são as pessoas nem registrar acesso")]
    public async Task Resumir_Situacoes_ContaTodas()
    {
        await TresPessoasAsync();
        _cenario.Verificador.ClearReceivedCalls();

        ResumoDasConvocacoesDaAnaliseDto resumo = (await _cenario.ResumirAsync(_primeira.Id)).Value!;

        resumo.Total.Should().Be(3);
        Quantidades(resumo).Should().Equal(
            ("ENVIO_NAO_CONCLUIDO", 1), ("DADO_AUSENTE_NA_INSCRICAO", 0), ("ESPERA_INDICACAO", 1),
            ("ESPERA_DISTRIBUICAO", 0), ("COM_BANCA", 1));
        _cenario.Verificador.ReceivedCalls().Should().BeEmpty();
        _cenario.Numeros.ReceivedCalls().Should().BeEmpty();
        _cenario.Identificacao.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "As opções dos filtros são as do edital, com cursos e cidades em ordem alfabética")]
    public async Task Resumir_Opcoes_SaoAsDoEdital()
    {
        ResumoDasConvocacoesDaAnaliseDto resumo = (await ComUmaChamada()).Value!;

        resumo.Total.Should().Be(0);
        resumo.Chamadas.Should().Equal(new ChamadaDaConvocacaoDto(_cenario.ChamadaAtual.ChamadaId, 1));
        resumo.Bancas.Should().Equal(new BancaDaConvocacaoDto(_primeira.Id, 1), new BancaDaConvocacaoDto(_segunda.Id, 2));
        resumo.Modalidades.Select(static modalidade => modalidade.Codigo).Should().Equal(Ppi, Pcd);
        resumo.Cursos.Should().Equal("Agronomia", "Medicina");
        resumo.CidadesDoLocalDeOferta.Should().Equal("Belém", "Marabá");
        resumo.TiposDeDeficiencia.Should().BeNull();
    }

    [Fact(DisplayName = "As bancas cadastradas são oferecidas depois das do edital, na ordem do cadastro")]
    public async Task Resumir_ComBancasCadastradas_VemDepoisDasDoEdital()
    {
        Guid[] cadastradas = [_cenario.Cadastrar(_segunda), _cenario.Cadastrar(_primeira)];

        ResumoDasConvocacoesDaAnaliseDto resumo = (await ComUmaChamada()).Value!;

        resumo.Bancas.Should().Equal(new BancaDaConvocacaoDto(_primeira.Id, 1), new BancaDaConvocacaoDto(_segunda.Id, 2),
            new BancaDaConvocacaoDto(cadastradas[0], 3), new BancaDaConvocacaoDto(cadastradas[1], 4));
    }

    [Theory(DisplayName = "Cada filtro restringe as quantidades e não encolhe as opções")]
    [InlineData("chamada", 1)]
    [InlineData("banca", 1)]
    [InlineData("modalidade", 1)]
    [InlineData("curso", 3)]
    [InlineData("cidade", 2)]
    [InlineData("desconhecido", 0)]
    public async Task Resumir_ComFiltro_RestringeSoAsQuantidades(string filtro, int total)
    {
        await TresPessoasAsync();
        ResumoDasConvocacoesDaAnaliseDto semFiltro = (await _cenario.ResumirAsync(_primeira.Id)).Value!;

        ResumoDasConvocacoesDaAnaliseDto resumo = (await _cenario.ResumirAsync(_primeira.Id, Com(filtro))).Value!;

        resumo.Total.Should().Be(total);
        resumo.Situacoes.Sum(static item => item.Quantidade).Should().Be(total);
        resumo.Should().BeEquivalentTo(semFiltro, opcoes => opcoes.Excluding(item => item.Total).Excluding(item => item.Situacoes));
    }

    [Fact(DisplayName = "Entre versões do edital, as opções se somam")]
    public async Task Resumir_DuasVersoes_SomaAsOpcoes()
    {
        _cenario.PublicarChamada();
        _cenario.RenomearOCurso("Medicina Veterinária");
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, _primeira, _segunda));
        _cenario.PublicarChamada();

        ResumoDasConvocacoesDaAnaliseDto resumo = (await _cenario.ResumirAsync(_primeira.Id)).Value!;

        resumo.Chamadas.Select(static chamada => chamada.Numero).Should().Equal(1, 2);
        resumo.Cursos.Should().Equal("Agronomia", "Medicina", "Medicina Veterinária");
        resumo.Bancas.Should().HaveCount(2);
    }

    [Fact(DisplayName = "A análise não informada ou inexistente é recusada no campo")]
    public async Task Resumir_SemAnalise_Recusa()
    {
        Result<ResumoDasConvocacoesDaAnaliseDto> semAnalise = await _cenario.ResumirAsync(null);
        Result<ResumoDasConvocacoesDaAnaliseDto> inexistente = await _cenario.ResumirAsync(Guid.CreateVersion7());

        semAnalise.Errors.Should().ContainSingle().Which.Field.Should().Be("analiseId");
        inexistente.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(IndicacaoDaBancaErrorCodes.AnaliseInexistente);
    }

    private static IEnumerable<(string, int)> Quantidades(ResumoDasConvocacoesDaAnaliseDto resumo) =>
        resumo.Situacoes.Select(static item => (item.Situacao.Codigo, item.Quantidade));

    private Task<Result<ResumoDasConvocacoesDaAnaliseDto>> ComUmaChamada()
    {
        _cenario.PublicarChamada();
        return _cenario.ResumirAsync(_primeira.Id);
    }

    // Na primeira chamada, uma pessoa com banca e uma esperando, em Belém; na segunda, uma sem envio.
    private async Task TresPessoasAsync()
    {
        ConvocacaoView comBanca = _cenario.QueEnviou(Ppi);
        await _cenario.IndicarAsync(_primeira.Id, _primeira.Id, comBanca.Id);
        _cenario.QueEnviou(Pcd, ofertaId: _emBelem);
        _cenario.PublicarChamada();
        _cenario.Convocada(Ppi);
    }

    private FiltrosPedidosDasConvocacoes Com(string filtro) => filtro switch
    {
        "chamada" => new() { ChamadaId = _cenario.ChamadaAtual.ChamadaId },
        "banca" => new() { BancaId = _primeira.Id },
        "modalidade" => new() { Modalidade = Pcd },
        "curso" => new() { Curso = "Medicina" },
        "cidade" => new() { CidadeDoLocalDeOferta = "Marabá" },
        _ => new() { Curso = "Curso que o edital não tem" },
    };
}

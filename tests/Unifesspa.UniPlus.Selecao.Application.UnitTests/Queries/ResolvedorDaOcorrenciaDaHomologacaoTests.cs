namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ResolvedorDaOcorrenciaDaHomologacaoTests
{
    private readonly CenarioDaApuracaoDaHomologacao _cenario = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResolverAsync_ProdutosComMesmoAto_EncontraCadaChave(bool preliminar)
    {
        await PrepararAsync();
        ProdutoDaFase produto = preliminar ? _cenario.Preliminar : _cenario.Definitivo;
        OcorrenciaDoItemDoEdital ocorrencia = _cenario.Ocorrencia(_cenario.Fase, produto);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverAsync(ocorrencia);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Ocorrencia.Should().Be(ocorrencia);
        resultado.Value.Fase.Produtos.Should().Contain(produto);
    }

    [Fact]
    public async Task ResolverAsync_FaseInexistente_RecusaFaseNaoEncontrada()
    {
        await PrepararAsync();
        FaseCronograma outra = CenarioDaApuracaoDaHomologacao.CriarFase(null, [_cenario.Preliminar]);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverAsync(_cenario.Ocorrencia(outra, _cenario.Preliminar));

        resultado.Error!.Code.Should().Be(MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada);
    }

    [Fact]
    public async Task ResolverAsync_FaseSemRegra_RecusaFaseSemRegra()
    {
        await _cenario.PrepararAsync(null, [_cenario.Preliminar]);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar));

        resultado.Error!.Code.Should().Be(HomologacaoDasInscricoesErrorCodes.FaseSemRegra);
    }

    [Fact]
    public async Task ResolverAsync_VersaoInexistente_RecusaVersaoNaoEncontrada()
    {
        await PrepararAsync();

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverAsync(
            _cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao + 1);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.VersaoNaoEncontrada");
    }

    [Fact]
    public async Task ResolverAsync_ChaveDeOutroResultado_RecusaItemDiferenteDaRegra()
    {
        ProdutoDaFase outro = CenarioDosProdutosPrevistos.Par(CenarioDosProdutosPrevistos.OutraMateria).Preliminar;
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Preliminar, outro]);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverAsync(_cenario.Ocorrencia(_cenario.Fase, outro));

        resultado.Error!.Code.Should().Be(HomologacaoDasInscricoesErrorCodes.ItemNaoCorrespondeAoResultado);
    }

    [Fact]
    public async Task ResolverAsync_CicloDiferenteDoVigente_RecusaCiclo()
    {
        await PrepararAsync();

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar, 2));

        resultado.Error!.Code.Should().Be(HomologacaoDasInscricoesErrorCodes.CicloNaoVigente);
    }

    [Fact]
    public async Task ResolverAsync_CicloIgualAoVigente_AceitaOcorrencia()
    {
        await PrepararAsync();

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar, 1));

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Ciclo.Numero.Should().Be(1);
    }

    [Fact]
    public async Task ResolverAsync_ItemNoSegundoCiclo_CarregaOCicloVigente()
    {
        await PrepararAsync();
        _cenario.PublicarOCicloSeguinteDe(_cenario.Preliminar);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar, 2));

        resultado.Value!.Ciclo.Numero.Should().Be(2);
    }

    [Fact]
    public async Task ResolverAsync_CicloPublicado_ExibeSituacaoENumero()
    {
        await PrepararAsync();
        _cenario.PublicarOCicloSeguinteDe(_cenario.Preliminar);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar, 2));

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Ciclo.EstaPublicado.Should().BeTrue();
        resultado.Value.Ciclo.Numero.Should().Be(2);
    }

    [Fact]
    public async Task ResolverAsync_CicloSemPublicacao_ExibeSituacaoENumero()
    {
        await PrepararAsync();

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar));

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Ciclo.EstaPublicado.Should().BeFalse();
        resultado.Value.Ciclo.Numero.Should().Be(1);
    }

    private async Task PrepararAsync() => await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Preliminar, _cenario.Definitivo]);
}

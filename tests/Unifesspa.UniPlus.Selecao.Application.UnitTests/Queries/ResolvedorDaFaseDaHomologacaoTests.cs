namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ResolvedorDaFaseDaHomologacaoTests
{
    private readonly CenarioDaApuracaoDaHomologacao _cenario = new();

    [Fact]
    public async Task ResolverDaFaseAsync_PreliminarEDefinitivoDeclarados_ResolveOPreliminar()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Definitivo, _cenario.Preliminar]);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverDaFaseAsync(_cenario.Fase.TipoFaseOrigemId);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Ocorrencia.Should().Be(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar));
    }

    [Fact]
    public async Task ResolverDaFaseAsync_SoDefinitivoDeclarado_ResolveODefinitivo()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Definitivo]);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverDaFaseAsync(_cenario.Fase.TipoFaseOrigemId);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Ocorrencia.Should().Be(_cenario.Ocorrencia(_cenario.Fase, _cenario.Definitivo));
    }

    [Fact]
    public async Task ResolverDaFaseAsync_ItemNaoPublicado_CarregaOPrimeiroCiclo()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Preliminar, _cenario.Definitivo]);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverDaFaseAsync(_cenario.Fase.TipoFaseOrigemId);

        resultado.Value!.Ciclo.Numero.Should().Be(1);
        resultado.Value.Ocorrencia.CicloDoItem.Should().Be(1);
    }

    [Fact]
    public async Task ResolverDaFaseAsync_ItemNoSegundoCiclo_CarregaOCicloVigente()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Preliminar, _cenario.Definitivo]);
        _cenario.PublicarOCicloSeguinteDe(_cenario.Preliminar);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverDaFaseAsync(_cenario.Fase.TipoFaseOrigemId);

        resultado.Value!.Ciclo.Numero.Should().Be(2);
        resultado.Value.Ocorrencia.CicloDoItem.Should().Be(2);
    }

    [Fact]
    public async Task ResolverDaFaseAsync_CicloPublicado_ExibeSituacaoENumero()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Preliminar, _cenario.Definitivo]);
        _cenario.PublicarOCicloSeguinteDe(_cenario.Preliminar);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverDaFaseAsync(_cenario.Fase.TipoFaseOrigemId);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Ciclo.EstaPublicado.Should().BeTrue();
        resultado.Value.Ciclo.Numero.Should().Be(2);
    }

    [Fact]
    public async Task ResolverDaFaseAsync_CicloSemPublicacao_ExibeSituacaoENumero()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Preliminar]);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverDaFaseAsync(_cenario.Fase.TipoFaseOrigemId);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Ciclo.EstaPublicado.Should().BeFalse();
        resultado.Value.Ciclo.Numero.Should().Be(1);
    }

    [Fact]
    public async Task ResolverDaFaseAsync_FaseDeOutroTipo_RecusaFaseNaoEncontrada()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Preliminar]);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverDaFaseAsync(Guid.CreateVersion7());

        resultado.Error!.Code.Should().Be(MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada);
    }

    [Fact]
    public async Task ResolverDaFaseAsync_FaseSemRegra_RecusaFaseSemRegra()
    {
        await _cenario.PrepararAsync(null, [_cenario.Preliminar]);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverDaFaseAsync(_cenario.Fase.TipoFaseOrigemId);

        resultado.Error!.Code.Should().Be(HomologacaoDasInscricoesErrorCodes.FaseSemRegra);
    }

    [Fact]
    public async Task ResolverDaFaseAsync_VersaoInexistente_RecusaVersaoNaoEncontrada()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Preliminar]);

        Result<HomologacaoResolvida> resultado = await _cenario.ResolverDaFaseAsync(_cenario.Fase.TipoFaseOrigemId, _cenario.NumeroDaVersao + 1);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.VersaoNaoEncontrada");
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LeituraDoRecursoParaAUnidadeTests
{
    private readonly CenarioDoRecursoDeUmaChamada _apoio = new();

    [Fact]
    public async Task LerParaAUnidade_AutomaticoComBancaApta_DevolveEscolhaEBancasEAptidao()
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = Documental();
        RecursoDeChamadaParaAUnidade resultado = await LerAsync(julgamento);
        resultado.Decisao.Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.Escolhida);
        resultado.Decisao.Banca.Should().Be(_apoio.Habilitacao.BancaDeRecursosDaFase);
        resultado.Bancas.Should().NotBeNull();
        resultado.Aptidao!.Bancas.Should().ContainSingle(banca => banca.Id == resultado.Decisao.Banca && banca.Apta);
    }

    [Fact]
    public async Task LerParaAUnidade_AutomaticoSemBancaApta_DevolveBancasEAptidao()
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        _apoio.Cenario.Encerradas(_apoio.Habilitacao.BancaDeRecursosDaFase);
        RecursoDeChamadaParaAUnidade resultado = await LerAsync(Documental());
        resultado.Decisao.Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.SemBancaApta);
        resultado.Bancas.Should().NotBeNull();
        resultado.Aptidao!.Bancas.Should().ContainSingle(banca => !banca.Apta);
    }

    [Fact]
    public async Task LerParaAUnidade_AutomaticoSemDestinoDefinido_DevolveBancasEAptidao()
    {
        BancaDaEtapa primeira = BancasDaChamadaDeTeste.Banca("documental_1", TipoDeBanca.AnaliseDocumental);
        BancaDaEtapa segunda = BancasDaChamadaDeTeste.Banca("documental_2", TipoDeBanca.AnaliseDocumental);
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.PublicarSemBancaDeRecurso([primeira, segunda]));
        _apoio.Cenario.Resultados.NaoConcluiuOEnvioAsync(default, default, default).ReturnsForAnyArgs(true);
        RecursoDeChamadaParaAUnidade resultado = await LerAsync(Documental());
        resultado.Decisao.Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.DestinoNaoDefinido);
        resultado.Bancas.Should().NotBeNull();
        resultado.Aptidao!.Bancas.Should().HaveCount(2).And.OnlyContain(banca => banca.Apta);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LerParaAUnidade_ManualOuSemModo_DevolveBancasEAptidao(bool definido)
    {
        _apoio.Cenario.Modo(definido ? new FormaEmVigor(FormaDeEncaminhamento.Manual, 1) : FormaEmVigor.SemDefinicao);
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        RecursoDeChamadaParaAUnidade resultado = await LerAsync(Documental());
        resultado.Decisao.Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.UnidadeEscolheABanca);
        resultado.Bancas.Should().NotBeNull();
        resultado.Aptidao!.Bancas.Should().ContainSingle(banca => banca.Apta);
        await _apoio.Cenario.Composicoes.Received().ObterDaBancaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LerParaAUnidade_BancasMudaram_DevolveDadosNulosSemLerComposicao()
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = Documental();
        BancasDoRecursoDaChamada leitura = Leitura();
        BancasDoRecurso reunida = (await leitura.LerAsync(julgamento, CancellationToken.None))!;
        RecursoDeChamadaParaAUnidade resultado = await Distribuicao(leitura).LerParaAUnidadeAsync(
            _apoio.Processo, julgamento, reunida with { PrimeiraBancaDaAnalise = Guid.CreateVersion7() }, CancellationToken.None);
        await ConferirAusenciaAsync(resultado, SituacaoDoEncaminhamentoDaChamada.BancasMudaram);
    }

    [Fact]
    public async Task LerParaAUnidade_SemConvocacao_DevolveDadosNulosSemLerComposicao()
    {
        _apoio.Convocar(Guid.CreateVersion7(), _apoio.Habilitacao.Publicar());
        RecursoDeChamadaParaAUnidade resultado = await LerAsync(Documental());
        await ConferirAusenciaAsync(resultado, SituacaoDoEncaminhamentoDaChamada.ConvocacaoNaoEncontrada);
    }

    [Fact]
    public async Task LerParaAUnidade_AnaliseNaoIdentificada_DevolveDadosNulosSemLerComposicao()
    {
        BancaDaEtapa primeira = BancasDaChamadaDeTeste.Banca("avaliadora_primeira", TipoDeBanca.AnaliseDocumental);
        BancaDaEtapa outra = BancasDaChamadaDeTeste.Banca("avaliadora_outra", TipoDeBanca.AnaliseDocumental);
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, primeira, outra);
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.PublicarCom(etapa,
            new Dictionary<string, string[]?> { ["avaliadora_primeira"] = ["LB_PPI"], ["avaliadora_outra"] = null }));
        RecursoDeChamadaParaAUnidade resultado = await LerAsync(_apoio.ComRecurso(etapa.Id, TipoMotivoDeDecisao.AnaliseDocumental));
        await ConferirAusenciaAsync(resultado, SituacaoDoEncaminhamentoDaChamada.AnaliseNaoIdentificada);
    }

    [Fact]
    public async Task DecidirAsync_Manual_NaoLeAptidao()
    {
        _apoio.Cenario.Modo(new FormaEmVigor(FormaDeEncaminhamento.Manual, 1));
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = Documental();
        DistribuicaoDoRecursoDeChamada distribuicao = Distribuicao(Leitura());
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas = await distribuicao.ReunirAsync([julgamento], CancellationToken.None);
        Dictionary<JulgamentoDeRecurso, DecisaoDoEncaminhamentoDaChamada> decisoes = await distribuicao.DecidirAsync(_apoio.Processo, reunidas, CancellationToken.None);
        decisoes[julgamento].Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.UnidadeEscolheABanca);
        await _apoio.Cenario.Composicoes.DidNotReceive().ObterDaBancaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _apoio.Cenario.Julgamentos.DidNotReceive().ContarSemDecisaoPorBancaAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    private JulgamentoDeRecurso Documental() => _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

    private BancasDoRecursoDaChamada Leitura() => new(_apoio.Cenario.Convocacoes,
        new ConfiguracaoVigenteDoProcesso(_apoio.Cenario.Processos, _apoio.Cenario.LeitorDaChamada));

    private DistribuicaoDoRecursoDeChamada Distribuicao(BancasDoRecursoDaChamada leitura) =>
        new(leitura, _apoio.Cenario.Formas, _apoio.Cenario.Aptidao);

    private async Task<RecursoDeChamadaParaAUnidade> LerAsync(JulgamentoDeRecurso julgamento)
    {
        BancasDoRecursoDaChamada leitura = Leitura();
        BancasDoRecurso? reunida = await leitura.LerAsync(julgamento, CancellationToken.None);
        return await Distribuicao(leitura).LerParaAUnidadeAsync(_apoio.Processo, julgamento, reunida, CancellationToken.None);
    }

    private async Task ConferirAusenciaAsync(RecursoDeChamadaParaAUnidade resultado, SituacaoDoEncaminhamentoDaChamada situacao)
    {
        resultado.Decisao.Situacao.Should().Be(situacao);
        resultado.Bancas.Should().BeNull();
        resultado.Aptidao.Should().BeNull();
        await _apoio.Cenario.Composicoes.DidNotReceive().ObterDaBancaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _apoio.Cenario.Julgamentos.DidNotReceive().ContarSemDecisaoPorBancaAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }
}

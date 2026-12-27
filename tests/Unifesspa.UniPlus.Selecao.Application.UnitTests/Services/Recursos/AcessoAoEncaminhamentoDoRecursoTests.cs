namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AcessoAoEncaminhamentoDoRecursoTests
{
    private readonly EditalComAnaliseDocumentalDeTeste _edital = new();
    private readonly HabilitacaoComRecursoDeTeste _habilitacao = new();
    private readonly IJulgamentosDeRecurso _julgamentos = Substitute.For<IJulgamentosDeRecurso>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly Guid _julgamento = Guid.CreateVersion7();

    [Fact]
    public async Task DecidirAsync_JulgamentoInexistente_NegaSemLerVersaoOuPermissao()
    {
        (await DecidirAsync()).Resultado.Should().Be(ResultadoDoAcesso.Negado);
        await _processos.DidNotReceiveWithAnyArgs().ObterVersaoVigenteAsync(default, default, default);
        await _verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }

    [Fact]
    public async Task DecidirAsync_SemVersaoVigente_Nega()
    {
        Endereco(_edital.Lugar);
        (await DecidirAsync()).Resultado.Should().Be(ResultadoDoAcesso.Negado);
        await _verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }

    [Fact]
    public async Task DecidirAsync_VersaoIlegivel_LancaExcecao()
    {
        Endereco(_edital.Lugar);
        _processos.ObterVersaoVigenteAsync(default, default, default).ReturnsForAnyArgs(_edital.Versao);
        Func<Task> decidir = async () => await DecidirAsync();
        await decidir.Should().ThrowAsync<InvalidOperationException>();
        await _verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }

    [Fact]
    public async Task DecidirAsync_EtapaComUnidade_UsaUnidadeDaEtapa()
    {
        ConfiguracaoPublicada configuracao = _habilitacao.Publicar();
        EtapaProcesso etapa = configuracao.Avaliacao.Etapas[0];
        etapa.DefinirUnidadeDasBancas(UnidadesDeTeste.Ceps);
        Preparar(configuracao, LugarDaDecisao.DaEtapa(etapa.Id));
        (await DecidirAsync()).Julgamento!.Unidade.UnidadeId.Should().Be(UnidadesDeTeste.Ceps.OrigemId);
    }

    [Fact]
    public async Task DecidirAsync_EtapaSemUnidade_UsaUnidadeDaFase()
    {
        ConfiguracaoPublicada configuracao = _habilitacao.Publicar();
        Preparar(configuracao, LugarDaDecisao.DaEtapa(configuracao.Avaliacao.Etapas[0].Id));
        (await DecidirAsync()).Julgamento!.Unidade.UnidadeId.Should().Be(UnidadesDeTeste.Cga.OrigemId);
    }

    [Fact]
    public async Task DecidirAsync_LugarDaFase_ConsultaPermissaoComUnidadeFaseEProcesso()
    {
        ConfiguracaoPublicada configuracao = _habilitacao.Publicar();
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.Single();
        Preparar(configuracao, LugarDaDecisao.DaFase(fase.TipoFaseOrigemId));
        AcessoAoJulgamentoSemBanca acesso = await DecidirAsync();
        acesso.Julgamento.Should().Be(new JulgamentoSobAcesso(_edital.ProcessoId, _julgamento, new(fase.Id, UnidadesDeTeste.Cga.OrigemId)));
        await _verificador.Received(1).ExigirAsync(PermissaoSelecao.BancasIndicar.Requisito,
            Arg.Is<ResourceContext?>(r => r!.UnidadeProprietariaId == UnidadesDeTeste.Cga.OrigemId
                && r.ProcessoId == _edital.ProcessoId && r.ResourceId == fase.Id), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DecidirAsync_LugarAusente_NegaSemConsultarPermissao()
    {
        Preparar(_habilitacao.Publicar(), LugarDaDecisao.DaEtapa(Guid.CreateVersion7()));
        (await DecidirAsync()).Resultado.Should().Be(ResultadoDoAcesso.Negado);
        await _verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }

    [Fact]
    public async Task DecidirAsync_SemPermissao_DevolveRecusaSemJulgamento()
    {
        Preparar(_habilitacao.Publicar(), LugarDaDecisao.DaFase(_habilitacao.Fase));
        _verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Impedido);
        AcessoAoJulgamentoSemBanca acesso = await DecidirAsync();
        acesso.Resultado.Should().Be(ResultadoDoAcesso.Impedido);
        acesso.Julgamento.Should().BeNull();
    }

    private Task<AcessoAoJulgamentoSemBanca> DecidirAsync() => new AcessoAoEncaminhamentoDoRecurso(
        _julgamentos, new ConfiguracaoVigenteDoProcesso(_processos, _codecs), new FakeTimeProvider(DateTimeOffset.UnixEpoch))
        .DecidirAsync(_verificador, (_edital.ProcessoId, _julgamento), CancellationToken.None);

    private void Endereco(LugarDaDecisao lugar) => _julgamentos.ObterEnderecoAsync(_edital.ProcessoId, _julgamento, Arg.Any<CancellationToken>())
        .Returns(new EnderecoDoJulgamento(_edital.ProcessoId, lugar));

    private void Preparar(ConfiguracaoPublicada configuracao, LugarDaDecisao lugar)
    {
        Endereco(lugar);
        _processos.ObterVersaoVigenteAsync(default, default, default).ReturnsForAnyArgs(_edital.Versao);
        _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        EnvelopeReidratado lido = _edital.Envelope;
        _codecs.Reidratar(_edital.Versao).Returns(Result<EnvelopeReidratado>.Success(new(
            configuracao, lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo)));
        _verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
    }
}

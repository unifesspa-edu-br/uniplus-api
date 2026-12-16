namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.GradeDeInscricoes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeituraDaGradeDoProcessoTests
{
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();

    [Fact]
    public async Task LerAsync_Rascunho_LeConfiguracaoDoProcesso()
    {
        ProcessoSeletivo processo = ProcessosDeTeste.SemConfiguracao("Processo", OrigemCandidatos.InscricaoPropria);
        _processos.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        using CancellationTokenSource cancelamento = new();
        Result<GradeDeInscricoesDoProcesso> resultado = await new LeituraDaGradeDoProcesso(_processos, _codecs)
            .LerAsync(processo.Id, Estado(SituacaoDoProcessoSeletivo.Rascunho), cancelamento.Token);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.NumeroDeOpcoesDeCurso.Should().Be(processo.Declaracao().Vagas.OpcoesDeCurso.Numero);
        resultado.Value.Ofertas.Should().BeEmpty();
        await _processos.Received(1).ObterComConfiguracaoAsync(processo.Id, cancelamento.Token);
        await _processos.DidNotReceiveWithAnyArgs().ObterVersaoAtualAsync(default, default);
    }

    [Fact]
    public async Task LerAsync_RascunhoInexistente_RetornaNaoEncontrado()
    {
        Result<GradeDeInscricoesDoProcesso> resultado = await new LeituraDaGradeDoProcesso(_processos, _codecs)
            .LerAsync(Guid.NewGuid(), Estado(SituacaoDoProcessoSeletivo.Rascunho), default);
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact]
    public async Task LerAsync_Publicado_UsaConfiguracaoDaVersaoAtual()
    {
        Guid processoId = Guid.NewGuid();
        Guid ofertaId = Guid.NewGuid();
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(processoId);
        configuracao = OfertasDeTeste.ComOpcoesDeCurso(OfertasDeTeste.ComDistribuicao(configuracao, OfertasDeTeste.Distribuicao(ofertaId, "AC")), 2);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, configuracao);
        Result<GradeDeInscricoesDoProcesso> resultado = await new LeituraDaGradeDoProcesso(_processos, _codecs)
            .LerAsync(processoId, Estado(SituacaoDoProcessoSeletivo.Publicado), default);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.NumeroDeOpcoesDeCurso.Should().Be(2);
        resultado.Value.Ofertas.Should().ContainSingle().Which.OfertaCursoOrigemId.Should().Be(ofertaId);
        await _processos.Received(1).ObterVersaoAtualAsync(processoId, default);
        await _processos.DidNotReceiveWithAnyArgs().ObterComConfiguracaoAsync(default, default);
    }

    [Theory]
    [InlineData(SituacaoDoProcessoSeletivo.Cancelado)]
    [InlineData(SituacaoDoProcessoSeletivo.Encerrado)]
    public async Task LerAsync_ComVersaoPublicada_UsaVersaoAtual(SituacaoDoProcessoSeletivo situacao)
    {
        Guid processoId = Guid.NewGuid();
        Guid ofertaId = Guid.NewGuid();
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(processoId);
        configuracao = OfertasDeTeste.ComDistribuicao(configuracao, OfertasDeTeste.Distribuicao(ofertaId, "AC"));
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, configuracao);

        Result<GradeDeInscricoesDoProcesso> resultado = await new LeituraDaGradeDoProcesso(_processos, _codecs)
            .LerAsync(processoId, new EstadoDoProcesso(Guid.NewGuid(), situacao, true), default);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Ofertas.Should().ContainSingle().Which.OfertaCursoOrigemId.Should().Be(ofertaId);
        await _processos.Received(1).ObterVersaoAtualAsync(processoId, default);
        await _processos.DidNotReceiveWithAnyArgs().ObterComConfiguracaoAsync(default, default);
    }

    [Fact]
    public async Task LerAsync_CodecRecusaEnvelope_PropagaErro()
    {
        Guid processoId = Guid.NewGuid();
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(processoId);
        DomainError erro = new(ErrosCodecEnvelope.IntegridadeViolada, "Integridade violada.");
        _processos.ObterVersaoAtualAsync(processoId, default).Returns(versao);
        _codecs.LeAVersao(versao.SchemaVersion).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(erro));
        Result<GradeDeInscricoesDoProcesso> resultado = await new LeituraDaGradeDoProcesso(_processos, _codecs)
            .LerAsync(processoId, Estado(SituacaoDoProcessoSeletivo.Publicado), default);
        resultado.IsFailure.Should().BeTrue();
        resultado.Error.Should().Be(erro);
    }

    private static EstadoDoProcesso Estado(SituacaoDoProcessoSeletivo situacao) =>
        new(Guid.NewGuid(), situacao, situacao != SituacaoDoProcessoSeletivo.Rascunho);
}

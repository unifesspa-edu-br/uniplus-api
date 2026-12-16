namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TestesDaConsultaDasDistribuicoesDoProcesso
{
    private static readonly Guid ProcessoId = Guid.CreateVersion7();
    private static readonly Guid OfertaId = Guid.CreateVersion7();
    private static readonly Guid OutraOfertaId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly IDistribuicoesDoProcessoReader _leitor = Substitute.For<IDistribuicoesDoProcessoReader>();
    private readonly IOfertaCursoReader _ofertas = Substitute.For<IOfertaCursoReader>();

    public TestesDaConsultaDasDistribuicoesDoProcesso()
    {
        _processos.ObterEstadoAsync(ProcessoId, default).Returns(new EstadoDoProcesso(Guid.CreateVersion7(), SituacaoDoProcessoSeletivo.Publicado, true));
        _verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        _leitor.LerAsync(ProcessoId, default).Returns(new ContagensDasDistribuicoes(0, []));
        _ofertas.ListarIdentificacoesAtuaisPorIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), default).Returns([]);
    }

    [Fact]
    public async Task Handle_ProcessoInexistente_RecusaSemLerDados()
    {
        _processos.ObterEstadoAsync(ProcessoId, default).Returns((EstadoDoProcesso?)null);
        Result<DistribuicoesDoProcessoDto> resultado = await ExecutarAsync();
        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
        await ConferirAusenciaDeLeiturasAsync();
    }

    [Fact]
    public async Task Handle_SemPermissao_RecusaSemLerDados()
    {
        _verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result<DistribuicoesDoProcessoDto> resultado = await ExecutarAsync();
        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
        await ConferirAusenciaDeLeiturasAsync();
    }

    [Fact]
    public async Task Handle_Rascunho_RetornaGradeSemLerContagens()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo");
        processo.DefinirOpcoesDeCurso(new(1, false)).IsSuccess.Should().BeTrue();
        _processos.ObterEstadoAsync(ProcessoId, default).Returns(new EstadoDoProcesso(Guid.CreateVersion7(), SituacaoDoProcessoSeletivo.Rascunho, false));
        _processos.ObterComConfiguracaoAsync(ProcessoId, default).Returns(processo);
        Result<DistribuicoesDoProcessoDto> resultado = await ExecutarAsync();
        resultado.IsSuccess.Should().BeTrue();
        OfertaDistribuidaDto oferta = resultado.Value!.Ofertas.Should().ContainSingle().Subject;
        oferta.Opcoes.Should().ContainSingle().Which.TotalDeInscricoes.Should().Be(0);
        await _leitor.DidNotReceiveWithAnyArgs().LerAsync(default, default);
        await _ofertas.Received(1).ListarIdentificacoesAtuaisPorIdsAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(oferta.OfertaCursoId)), default);
    }

    [Fact]
    public async Task Handle_CanceladoSemPublicacao_UsaGradeDeclaradaSemLerContagens()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo");
        processo.DefinirOpcoesDeCurso(new(1, false)).IsSuccess.Should().BeTrue();
        _processos.ObterEstadoAsync(ProcessoId, default).Returns(new EstadoDoProcesso(Guid.CreateVersion7(), SituacaoDoProcessoSeletivo.Cancelado, false));
        _processos.ObterComConfiguracaoAsync(ProcessoId, default).Returns(processo);

        Result<DistribuicoesDoProcessoDto> resultado = await ExecutarAsync();

        resultado.IsSuccess.Should().BeTrue();
        OfertaDistribuidaDto oferta = resultado.Value!.Ofertas.Should().ContainSingle().Subject;
        oferta.Opcoes.Should().ContainSingle().Which.TotalDeInscricoes.Should().Be(0);
        await _processos.Received(1).ObterComConfiguracaoAsync(ProcessoId, default);
        await _processos.DidNotReceiveWithAnyArgs().ObterVersaoAtualAsync(default, default);
        await _leitor.DidNotReceiveWithAnyArgs().LerAsync(default, default);
    }

    [Fact]
    public async Task Handle_VersaoSemOfertasComInscricoesEnviadas_RetornaOfertasVazias()
    {
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(ProcessoId);
        configuracao = OfertasDeTeste.ComDistribuicao(configuracao);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, configuracao);
        _leitor.LerAsync(ProcessoId, default).Returns(new ContagensDasDistribuicoes(3, []));

        Result<DistribuicoesDoProcessoDto> resultado = await ExecutarAsync();

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Ofertas.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_Publicado_MontaContagensEIdentificacoesEmUmaLeitura()
    {
        ConfigurarGradePublicada();
        _leitor.LerAsync(ProcessoId, default).Returns(new ContagensDasDistribuicoes(3, [new(OfertaId, 1, 3, 0, [new("AC", "AC", 3)])]));
        Guid curso = Guid.CreateVersion7();
        _ofertas.ListarIdentificacoesAtuaisPorIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), default)
            .Returns([new IdentificacaoAtualDaOferta(OfertaId, curso, "CURSO", null)]);
        Result<DistribuicoesDoProcessoDto> resultado = await ExecutarAsync();
        resultado.IsSuccess.Should().BeTrue();
        OfertaDistribuidaDto oferta = resultado.Value!.Ofertas.Single(item => item.OfertaCursoId == OfertaId);
        oferta.Opcoes[0].TotalDeInscricoes.Should().Be(3);
        oferta.Curso!.Id.Should().Be(curso);
        await _ofertas.Received(1).ListarIdentificacoesAtuaisPorIdsAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2 && ids.Contains(OfertaId) && ids.Contains(OutraOfertaId)), default);
    }

    [Fact]
    public async Task Handle_FalhaDasContagens_PropagaExcecao()
    {
        ConfigurarGradePublicada();
        _leitor.LerAsync(ProcessoId, default).Returns<Task<ContagensDasDistribuicoes>>(_ => throw new InvalidOperationException("Falha de leitura"));
        await ((Func<Task>)ExecutarAsync).Should().ThrowAsync<InvalidOperationException>().WithMessage("Falha de leitura");
        await _ofertas.DidNotReceiveWithAnyArgs().ListarIdentificacoesAtuaisPorIdsAsync(default!, default);
    }

    [Fact]
    public async Task Handle_FalhaDaGrade_PropagaErro()
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId);
        DomainError erro = new("Snapshot.Ilegivel", "Falha na leitura.");
        _processos.ObterVersaoAtualAsync(ProcessoId, default).Returns(versao);
        _codecs.LeAVersao(versao.SchemaVersion).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(erro));
        Result<DistribuicoesDoProcessoDto> resultado = await ExecutarAsync();
        resultado.Error.Should().Be(erro);
        await _leitor.DidNotReceiveWithAnyArgs().LerAsync(default, default);
        await _ofertas.DidNotReceiveWithAnyArgs().ListarIdentificacoesAtuaisPorIdsAsync(default!, default);
    }

    private void ConfigurarGradePublicada()
    {
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(ProcessoId);
        configuracao = OfertasDeTeste.ComOpcoesDeCurso(OfertasDeTeste.ComDistribuicao(configuracao,
            OfertasDeTeste.Distribuicao(OfertaId, "AC"), OfertasDeTeste.Distribuicao(OutraOfertaId, "AC")), 1);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, configuracao);
    }

    private async Task ConferirAusenciaDeLeiturasAsync()
    {
        await _processos.DidNotReceiveWithAnyArgs().ObterComConfiguracaoAsync(default, default);
        await _processos.DidNotReceiveWithAnyArgs().ObterVersaoAtualAsync(default, default);
        await _leitor.DidNotReceiveWithAnyArgs().LerAsync(default, default);
        await _ofertas.DidNotReceiveWithAnyArgs().ListarIdentificacoesAtuaisPorIdsAsync(default!, default);
    }

    private Task<Result<DistribuicoesDoProcessoDto>> ExecutarAsync() => ObterDistribuicoesDoProcessoQueryHandler.Handle(
        new(ProcessoId), new AcessoAoAcompanhamentoDoProcesso(_processos, _verificador),
        new LeituraDaGradeDoProcesso(_processos, _codecs), _leitor, _ofertas, TimeProvider.System, default);
}

namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed partial class LeituraDoContextoDasNotasTests
{
    [Fact]
    public async Task ConferirAsync_ConflitoDoInep_DevolveMesmoImpedimentoSemTravarOuGravar()
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        PrepararConflitoComDuasLinhas(conflito, curso);
        await EventoDaDecisaoSobreNotaTests.PrepararDecisaoAsync(_cenario, SentidoDoMotivo.Favoravel);
        INotasDaDecisaoDeRecurso repositorio = RepositorioComJulgamento();
        AplicacaoDaDecisaoSobreNota aplicacao = new(_cenario.Processos, repositorio, CriarLeitura(edital));
        _cenario.Processos.ClearReceivedCalls();
        DomainError? impedimento = await aplicacao.ConferirAsync(_cenario.Julgamento.ProcessoSeletivoId, _cenario.Julgamento.Id, _cenario.Julgamento.Decisao!.Id, default);
        await _cenario.Processos.DidNotReceiveWithAnyArgs().TravarSemImpedirLinhasFilhasAsync(default, default);
        await repositorio.DidNotReceiveWithAnyArgs().JaProcessadaAsync(default, default);
        repositorio.DidNotReceive().Adicionar(Arg.Any<NotasDaDecisaoDeRecurso>(), Arg.Any<DecisaoComNotaProcessada>());
        ResultadoDaAplicacaoDaNota resultado = await AplicarAsync(repositorio, edital);
        impedimento.Should().NotBeNull();
        impedimento!.Code.Should().Be(JulgamentoDeRecursoErrorCodes.ConflitoDoInep);
        impedimento.Should().Be(resultado.Impedimento);
    }

    [Fact(DisplayName = "A evidência de outra edição impede a aplicação sem gravar")]
    public async Task ConferirEAplicarAsync_EvidenciaDeEdicaoNaoIndicada_LancamFalhaTecnica()
    {
        (_, ConfiguracaoPublicada edital, _) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        PrepararEvidencias(EvidenciaDoRetornoDoInep.SemResultado(2025));
        await EventoDaDecisaoSobreNotaTests.PrepararDecisaoAsync(_cenario, SentidoDoMotivo.Favoravel);
        INotasDaDecisaoDeRecurso repositorio = RepositorioComJulgamento();
        AplicacaoDaDecisaoSobreNota aplicacao = new(_cenario.Processos, repositorio, CriarLeitura(edital));
        Func<Task> conferir = async () => await aplicacao.ConferirAsync(_cenario.Julgamento.ProcessoSeletivoId,
            _cenario.Julgamento.Id, _cenario.Julgamento.Decisao!.Id, default);
        Func<Task> aplicar = async () => await aplicacao.AplicarAsync(_cenario.Julgamento.ProcessoSeletivoId,
            _cenario.Julgamento.Id, _cenario.Julgamento.Decisao!.Id, default);
        await conferir.Should().ThrowAsync<FalhaTecnicaNaAplicacaoDaNotaException>();
        await aplicar.Should().ThrowAsync<FalhaTecnicaNaAplicacaoDaNotaException>();
        repositorio.DidNotReceive().Adicionar(Arg.Any<NotasDaDecisaoDeRecurso>(), Arg.Any<DecisaoComNotaProcessada>());
    }

    [Fact]
    public async Task AplicarAsync_JaProcessada_NaoLeJulgamentoNemAdiciona()
    {
        (_, ConfiguracaoPublicada edital, _) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        INotasDaDecisaoDeRecurso repositorio = Substitute.For<INotasDaDecisaoDeRecurso>();
        Guid decisaoId = Guid.NewGuid();
        repositorio.JaProcessadaAsync(decisaoId, default).Returns(true);
        ResultadoDaAplicacaoDaNota resultado = await new AplicacaoDaDecisaoSobreNota(_cenario.Processos, repositorio, CriarLeitura(edital))
            .AplicarAsync(_cenario.Julgamento.ProcessoSeletivoId, _cenario.Julgamento.Id, decisaoId, default);
        resultado.Situacao.Should().Be(SituacaoDaAplicacaoDaNota.JaProcessada);
        await repositorio.DidNotReceive().ObterJulgamentoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        repositorio.DidNotReceive().Adicionar(Arg.Any<NotasDaDecisaoDeRecurso>(), Arg.Any<DecisaoComNotaProcessada>());
    }

    [Fact]
    public async Task AplicarAsync_AoConferirProcessamento_TravaAntes()
    {
        (_, ConfiguracaoPublicada edital, _) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        INotasDaDecisaoDeRecurso repositorio = Substitute.For<INotasDaDecisaoDeRecurso>();
        Guid processoId = _cenario.Julgamento.ProcessoSeletivoId;
        Guid decisaoId = Guid.NewGuid();
        repositorio.JaProcessadaAsync(decisaoId, default).Returns(true);
        await new AplicacaoDaDecisaoSobreNota(_cenario.Processos, repositorio, CriarLeitura(edital))
            .AplicarAsync(processoId, _cenario.Julgamento.Id, decisaoId, default);
        Received.InOrder(() =>
        {
            _ = _cenario.Processos.TravarSemImpedirLinhasFilhasAsync(processoId, default);
            _ = repositorio.JaProcessadaAsync(decisaoId, default);
        });
    }

    [Fact]
    public async Task AplicarAsync_ConflitoDoInep_DevolveImpedimentoSemAdicionar()
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        PrepararConflitoComDuasLinhas(conflito, curso);
        await EventoDaDecisaoSobreNotaTests.PrepararDecisaoAsync(_cenario, SentidoDoMotivo.Favoravel);
        INotasDaDecisaoDeRecurso repositorio = RepositorioComJulgamento();
        ResultadoDaAplicacaoDaNota resultado = await AplicarAsync(repositorio, edital);
        resultado.Situacao.Should().Be(SituacaoDaAplicacaoDaNota.Impedida);
        resultado.Impedimento!.Code.Should().Be(JulgamentoDeRecursoErrorCodes.ConflitoDoInep);
        repositorio.DidNotReceive().Adicionar(Arg.Any<NotasDaDecisaoDeRecurso>(), Arg.Any<DecisaoComNotaProcessada>());
    }

    [Fact]
    public async Task AplicarAsync_Desfavoravel_AdicionaProcessamentoSemLerEvidencias()
    {
        (_, ConfiguracaoPublicada edital, _) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        await EventoDaDecisaoSobreNotaTests.PrepararDecisaoAsync(_cenario, SentidoDoMotivo.Desfavoravel);
        INotasDaDecisaoDeRecurso repositorio = RepositorioComJulgamento();
        _evidencias.ClearReceivedCalls();
        ResultadoDaAplicacaoDaNota resultado = await AplicarAsync(repositorio, edital);
        resultado.Situacao.Should().Be(SituacaoDaAplicacaoDaNota.Aplicada);
        repositorio.Received(1).Adicionar(Arg.Is<NotasDaDecisaoDeRecurso>(n => n.Avaliacoes.Count == 0 && n.Lancamentos.Count == 0),
            Arg.Is<DecisaoComNotaProcessada>(p => p.DecisaoId == _cenario.Julgamento.Decisao!.Id));
        await _evidencias.DidNotReceive().LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>());
    }

    private INotasDaDecisaoDeRecurso RepositorioComJulgamento()
    {
        INotasDaDecisaoDeRecurso repositorio = Substitute.For<INotasDaDecisaoDeRecurso>();
        repositorio.ObterJulgamentoAsync(_cenario.Julgamento.ProcessoSeletivoId, _cenario.Julgamento.Id, default).Returns(_cenario.Julgamento);
        return repositorio;
    }

    private Task<ResultadoDaAplicacaoDaNota> AplicarAsync(INotasDaDecisaoDeRecurso repositorio, ConfiguracaoPublicada edital) =>
        new AplicacaoDaDecisaoSobreNota(_cenario.Processos, repositorio, CriarLeitura(edital)).AplicarAsync(
            _cenario.Julgamento.ProcessoSeletivoId, _cenario.Julgamento.Id, _cenario.Julgamento.Decisao!.Id, default);
}

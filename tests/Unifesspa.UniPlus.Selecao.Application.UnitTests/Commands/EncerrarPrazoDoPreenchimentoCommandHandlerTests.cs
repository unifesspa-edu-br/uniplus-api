namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EncerrarPrazoDoPreenchimentoCommandHandlerTests
{
    private static readonly DateTimeOffset Fim = DateTimeOffset.UnixEpoch.AddDays(1);
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();
    private readonly IEncerramentoDoPrazoRepository _encerramento = Substitute.For<IEncerramentoDoPrazoRepository>();
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();

    [Fact]
    public async Task Handle_SemArquivosDoEnviado_EncerraSemRemoverOuAgendarArquivos()
    {
        Guid preenchimento = Guid.NewGuid();
        Guid inscricao = Guid.NewGuid();
        ContextoDoEncerramento contexto = Contexto(inscricao, [], []);
        _encerramento.ObterAsync(preenchimento, default).Returns(contexto);
        _inscricoes.TentarAvancarRevisaoAsync(inscricao, 1, false, default).Returns(true);

        await Handler().Handle(new(preenchimento, Fim), default);

        _encerramento.Received(1).MarcarEncerrado(preenchimento, Fim);
        await _unidade.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_RetificacaoEstendePrazo_EncerraApenasNoNovoFim()
    {
        DateTimeOffset novoFim = Fim.AddDays(1);
        Guid preenchimento = PreenchimentoComPrazoRetificado(novoFim);

        await Handler().Handle(new(preenchimento, Fim), default);

        _encerramento.DidNotReceiveWithAnyArgs().MarcarEncerrado(default, default);
        await _unidade.DidNotReceive().SalvarAlteracoesAsync(default);

        _relogio.GetUtcNow().Returns(novoFim.AddSeconds(1));
        await Handler().Handle(new(preenchimento, novoFim), default);

        _encerramento.Received(1).MarcarEncerrado(preenchimento, novoFim);
        await _unidade.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_RevisaoDisputada_TerminaSemGravar()
    {
        Guid preenchimento = Guid.NewGuid();
        Guid inscricao = Guid.NewGuid();
        ContextoDoEncerramento contexto = Contexto(inscricao, [], []);
        _encerramento.ObterAsync(preenchimento, default).Returns(contexto);
        _inscricoes.TentarAvancarRevisaoAsync(inscricao, 1, false, default).Returns(false);
        await Handler().Handle(new(preenchimento, Fim), default);
        await _unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        _encerramento.DidNotReceiveWithAnyArgs().MarcarEncerrado(default, default);
    }

    [Fact]
    public async Task Handle_PrazoJaEncerrado_NaoGravaNovamente()
    {
        Guid preenchimento = Guid.NewGuid();
        ContextoDoEncerramento contexto = Contexto(Guid.NewGuid(), [], []) with { PrazoEncerradoNoFim = Fim };
        _encerramento.ObterAsync(preenchimento, default).Returns(contexto);
        await Handler().Handle(new(preenchimento, Fim), default);
        await _inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
        await _unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public async Task Handle_PrazoAlteradoOuAindaNaoVencido_NaoGrava(int diferencaDoFim, int segundosAposFim)
    {
        Guid preenchimento = Guid.NewGuid();
        Guid inscricao = Guid.NewGuid();
        ContextoDoEncerramento contexto = Contexto(inscricao, [], []);
        _encerramento.ObterAsync(preenchimento, default).Returns(contexto);
        _cenario.Configuracao.Coleta.Formularios.Single(f => f.Codigo == _cenario.Laudo.FormularioCodigo)
            .DeclararPrazoDeEnvio(new JanelaDeTempo(null, Fim.AddDays(diferencaDoFim)));
        _relogio.GetUtcNow().Returns(Fim.AddSeconds(segundosAposFim));
        await Handler().Handle(new(preenchimento, Fim), default);
        await _inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
        await _unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private ContextoDoEncerramento Contexto(Guid inscricao, IReadOnlyList<ApresentacaoDeDocumento> documentos,
        IReadOnlyList<ArquivoDaApresentacao> arquivos)
    {
        _cenario.Configuracao.Coleta.Formularios.Single(f => f.Codigo == _cenario.Laudo.FormularioCodigo)
            .DeclararPrazoDeEnvio(new JanelaDeTempo(null, Fim));
        _relogio.GetUtcNow().Returns(Fim.AddSeconds(1));
        return new(inscricao, _cenario.ProcessoId, _cenario.Laudo.FormularioCodigo.Valor, 1, null, documentos, arquivos, []);
    }

    private Guid PreenchimentoComPrazoRetificado(DateTimeOffset novoFim)
    {
        Guid preenchimento = Guid.NewGuid();
        Guid inscricao = Guid.NewGuid();
        ContextoDoEncerramento contexto = Contexto(inscricao, [], []);
        _encerramento.ObterAsync(preenchimento, default).Returns(contexto);
        _inscricoes.TentarAvancarRevisaoAsync(inscricao, 1, false, default).Returns(true);
        VersaoConfiguracao retificada = _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, novoFim);
        retificada.NumeroVersao.Should().Be(2);
        return preenchimento;
    }

    private EncerrarPrazoDoPreenchimentoCommandHandler Handler() => new(_encerramento, _inscricoes, _unidade, _relogio,
        new(_cenario.ResolverPrazo(), Substitute.For<IConvocacaoReader>(), _cenario.Processos, _cenario.Codecs));
}

namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Diagnostics.Metrics;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada.CenarioDoResultadoDaChamada;

public sealed class EncerramentoDosPrazosHandlersTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_FalhaAoListarProcessos_PropagaSemLerOuContarFalha(bool convocacoes)
    {
        using Cenario cenario = new(convocacoes, false);
        using MeterListener listener = new();
        long falhas = 0;
        listener.InstrumentPublished = (instrumento, leitor) => { if (instrumento.Meter == cenario.Medidor) leitor.EnableMeasurementEvents(instrumento); };
        listener.SetMeasurementEventCallback<long>((_, valor, _, _) => falhas += valor);
        listener.Start();
        InvalidOperationException erro = new("falha na lista");
        cenario.FalharNaListagem(erro);
        Func<Task> acao = async () => await cenario.Executar(CancellationToken.None);
        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(erro);
        cenario.VerificarNenhumProcessoLido();
        falhas.Should().Be(0);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Handle_ProcessoFalhoEProcessoValido_DevolveSomenteMensagensComPrazo(bool convocacoes, bool falhoPrimeiro)
    {
        using Cenario cenario = new(convocacoes, falhoPrimeiro);
        (Result<int> resposta, IEnumerable<object> mensagens) = await cenario.Executar(CancellationToken.None);
        resposta.IsSuccess.Should().BeTrue();
        resposta.Value.Should().Be(2);
        mensagens.Should().HaveCount(2).And.OnlyContain(m => m is EncerrarPrazoDoPreenchimentoCommand);
        mensagens.Cast<EncerrarPrazoDoPreenchimentoCommand>().Should().BeEquivalentTo(cenario.Esperadas);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_CanceladoDuranteLeitura_NaoContinuaParaOutroProcesso(bool convocacoes)
    {
        using Cenario cenario = new(convocacoes, true);
        using CancellationTokenSource cancelamento = new();
        cenario.CancelarNaLeitura(cancelamento);
        Func<Task> acao = async () => await cenario.Executar(cancelamento.Token);
        await acao.Should().ThrowAsync<OperationCanceledException>();
        cenario.VerificarProcessoValidoNaoLido();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Handle_FalhaDepoisDaPrimeiraLeitura_DescartaParciaisEPreservaProcessoValido(bool convocacoes, bool falhoPrimeiro)
    {
        using Cenario cenario = new(convocacoes, falhoPrimeiro);
        cenario.PrepararFalhaParcial();
        (Result<int> resposta, IEnumerable<object> mensagens) = await cenario.Executar(CancellationToken.None);
        resposta.IsSuccess.Should().BeTrue();
        resposta.Value.Should().Be(2);
        mensagens.Should().HaveCount(2).And.OnlyContain(m => m is EncerrarPrazoDoPreenchimentoCommand);
        mensagens.Cast<EncerrarPrazoDoPreenchimentoCommand>().Should().BeEquivalentTo(cenario.Esperadas);
        cenario.PrimeiraLeituraConcluida.Should().BeTrue();
        cenario.SegundaLeituraFalhou.Should().BeTrue();
    }

    private sealed class Cenario : IDisposable
    {
        private readonly CenarioDoResultadoDaChamada _dados = new();
        private readonly IEncerramentoDoPrazoRepository _repositorio = Substitute.For<IEncerramentoDoPrazoRepository>();
        private readonly Guid _falho = Guid.NewGuid();
        private readonly bool _convocacoes;
        private readonly ServiceProvider _servicos;
        private readonly MetricasDasFalhasDeLeituraDosPrazos _metricas = new();
        private readonly LeituraIsoladaDosPrazos _leitura;
        private readonly Guid[] _ids = [Guid.NewGuid(), Guid.NewGuid()];

        internal Cenario(bool convocacoes, bool falhoPrimeiro)
        {
            _convocacoes = convocacoes;
            _dados.Chamadas.DoProcessoAsync(_falho, Arg.Any<CancellationToken>()).Returns(_ => Task.FromException<IReadOnlyList<ChamadaPublicadaView>>(new InvalidOperationException()));
            PrepararProcesso();
            Guid[] processos = falhoPrimeiro ? [_falho, _dados.ProcessoId] : [_dados.ProcessoId, _falho];
            _repositorio.ListarProcessosAsync(Arg.Any<CancellationToken>()).Returns(processos);
            _repositorio.ListarProcessosDasConvocacoesAsync(Arg.Any<CancellationToken>()).Returns(processos);
            _servicos = CriarServicos();
            _leitura = new(_servicos.GetRequiredService<IServiceScopeFactory>(), _metricas, NullLogger<LeituraIsoladaDosPrazos>.Instance);
        }

        internal Meter Medidor => _metricas.Medidor;

        internal void FalharNaListagem(Exception erro)
        {
            _repositorio.ListarProcessosAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromException<IReadOnlyList<Guid>>(erro));
            _repositorio.ListarProcessosDasConvocacoesAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromException<IReadOnlyList<Guid>>(erro));
        }

        internal void VerificarNenhumProcessoLido()
        {
            _ = _dados.Processos.DidNotReceiveWithAnyArgs().ObterVersaoAtualAsync(default, default);
            _ = _dados.Chamadas.DidNotReceiveWithAnyArgs().DoProcessoAsync(default, default);
        }

        internal EncerrarPrazoDoPreenchimentoCommand[] Esperadas => [.. _ids.Select(id => new EncerrarPrazoDoPreenchimentoCommand(id, FimDoEnvio))];

        private void PrepararProcesso()
        {
            FaseCronograma fase = FaseDeHabilitacao();
            VersaoConfiguracao versao = _dados.Publicar(new(fase) { Formularios = [FormularioComFim(fase, FimDoEnvio)] });
            _dados.Processos.ObterVersaoAtualAsync(_dados.ProcessoId, Arg.Any<CancellationToken>()).Returns(versao);
            _dados.Convocar(_dados.Chamar(versao));
            _repositorio.ListarPreenchimentosAsync(_dados.ProcessoId, "HABILITACAO", FimDoEnvio, 100, Arg.Any<CancellationToken>()).Returns(_ids);
            _repositorio.TemEnvioDeConvocacaoAsync(_dados.ProcessoId, "HABILITACAO", FimDoEnvio, Arg.Any<CancellationToken>()).Returns(true);
            _repositorio.ListarPreenchimentosDasConvocacoesAsync(_dados.ProcessoId, "HABILITACAO", Arg.Any<IReadOnlyCollection<Guid>>(), 100, Arg.Any<CancellationToken>()).Returns(_ids);
        }

        internal bool PrimeiraLeituraConcluida { get; private set; }
        internal bool SegundaLeituraFalhou { get; private set; }

        internal void PrepararFalhaParcial()
        {
            FaseCronograma fase = FaseDeHabilitacao();
            VersaoConfiguracao versao = _dados.Publicar(new(fase)
            {
                Formularios = [FormularioComFim(fase, FimDoEnvio), FormularioComFim(fase, FimDoEnvio, "OUTRO")],
            });
            _dados.Processos.ObterVersaoAtualAsync(_falho, Arg.Any<CancellationToken>()).Returns(versao);
            if (_convocacoes) PrepararConvocacoesComFalha(versao);
            else PrepararFormulariosComFalha();
        }

        private void PrepararFormulariosComFalha()
        {
            int leituras = 0;
            _repositorio.ListarPreenchimentosAsync(_falho, Arg.Any<string>(), FimDoEnvio, 100, Arg.Any<CancellationToken>())
                .Returns(_ => ++leituras == 1 ? PrimeirosIds() : FalharNaSegunda());
        }

        private void PrepararConvocacoesComFalha(VersaoConfiguracao versao)
        {
            ChamadaPublicadaView[] saudaveis = [.. _dados.ChamadasDoProcesso];
            ChamadaPublicadaView primeira = _dados.Chamar(versao, 2);
            ChamadaPublicadaView segunda = _dados.Chamar(versao, 3);
            _dados.Convocar(primeira);
            _dados.Convocar(segunda);
            _dados.Chamadas.DoProcessoAsync(_dados.ProcessoId, Arg.Any<CancellationToken>()).Returns(saudaveis);
            _dados.Chamadas.DoProcessoAsync(_falho, Arg.Any<CancellationToken>()).Returns(new[] { primeira, segunda });
            _dados.Processos.ObterVersoesAsync(_falho, Arg.Any<CancellationToken>()).Returns(new[] { versao });
            _repositorio.TemEnvioDeConvocacaoAsync(_falho, Arg.Any<string>(), FimDoEnvio, Arg.Any<CancellationToken>()).Returns(true);
            int leituras = 0;
            _repositorio.ListarPreenchimentosDasConvocacoesAsync(_falho, Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(), 100, Arg.Any<CancellationToken>())
                .Returns(_ => ++leituras == 1 ? PrimeirosIds() : FalharNaSegunda());
        }

        private IReadOnlyList<Guid> PrimeirosIds()
        {
            PrimeiraLeituraConcluida = true;
            return [Guid.NewGuid()];
        }

        private IReadOnlyList<Guid> FalharNaSegunda()
        {
            SegundaLeituraFalhou = true;
            throw new InvalidOperationException();
        }

        private ServiceProvider CriarServicos()
        {
            ServiceCollection servicos = new();
            servicos.AddScoped(_ => new PrazosAEncerrarDoProcesso(new PrazoDoFormularioResolver(_dados.Processos, _dados.Codecs), _repositorio));
            servicos.AddScoped(_ => new PrazosAEncerrarDasConvocacoes(new ChamadasDoProcesso(_dados.Chamadas, _dados.Processos, _dados.Codecs),
                _dados.Convocacoes, _repositorio, NullLogger<PrazosAEncerrarDasConvocacoes>.Instance));
            return servicos.BuildServiceProvider();
        }

        internal async Task<(Unifesspa.UniPlus.Kernel.Results.Result<int> Resposta, IEnumerable<object> Mensagens)> Executar(CancellationToken token)
        {
            IOptions<EncerramentoDoPrazoOptions> opcoes = Options.Create(new EncerramentoDoPrazoOptions());
            RelogioFixo relogio = new(_dados.Agora);
            return _convocacoes
                ? await EncerrarPrazosDasConvocacoesCommandHandler.Handle(new(), _repositorio, _leitura, opcoes, relogio, token)
                : await EncerrarPrazosVencidosCommandHandler.Handle(new(), _repositorio, _leitura, opcoes, relogio, token);
        }

        internal void CancelarNaLeitura(CancellationTokenSource cancelamento)
        {
            _dados.Processos.ObterVersaoAtualAsync(_falho, Arg.Any<CancellationToken>()).Returns(_ => { cancelamento.Cancel(); return Task.FromCanceled<VersaoConfiguracao?>(cancelamento.Token); });
            _dados.Chamadas.DoProcessoAsync(_falho, Arg.Any<CancellationToken>()).Returns(_ => { cancelamento.Cancel(); return Task.FromCanceled<IReadOnlyList<ChamadaPublicadaView>>(cancelamento.Token); });
        }

        internal void VerificarProcessoValidoNaoLido()
        {
            _ = _dados.Processos.DidNotReceive().ObterVersaoAtualAsync(_dados.ProcessoId, Arg.Any<CancellationToken>());
            _ = _dados.Chamadas.DidNotReceive().DoProcessoAsync(_dados.ProcessoId, Arg.Any<CancellationToken>());
        }

        public void Dispose() { _servicos.Dispose(); _metricas.Dispose(); }
    }
}

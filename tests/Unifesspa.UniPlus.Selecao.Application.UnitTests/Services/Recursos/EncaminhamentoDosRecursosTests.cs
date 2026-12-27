namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.RecursoContraAClassificacaoDoPsr;

/// <summary>O julgamento em curso vai à única banca que o edital em vigor permite, fica com ela depois, e aguarda quando não há uma só.</summary>
public sealed class EncaminhamentoDosRecursosTests
{
    private static readonly byte[] Psr = CenarioDoRecurso.BytesDoEdital(CenarioDoRecurso.Psr);
    private static readonly Guid VersaoDoPrazo = Guid.CreateVersion7();
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly Guid OutraBanca = Guid.CreateVersion7();

    private readonly CenarioDoEncaminhamento _cenario = new();

    [Theory(DisplayName = "Com o edital publicado, o recurso contra a classificação vai à banca de recursos do resultado final")]
    [InlineData(CenarioDoRecurso.Psr)]
    [InlineData(CenarioDoRecurso.Medicina)]
    public async Task EditalPublicado_VaiABancaDoResultadoFinal(string edital)
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        VersaoConfiguracao vigente = _cenario.Vigora(julgamento, CenarioDoRecurso.BytesDoEdital(edital));

        await _cenario.EncaminharAsync(julgamento);

        EncaminhamentoDoRecurso encaminhamento = julgamento.Encaminhamentos.Should().ContainSingle().Subject;
        encaminhamento.BancaId.Should().Be(BancaDoResultadoFinal(vigente));
        encaminhamento.VersaoRegenteId.Should().Be(VersaoDoPrazo).And.NotBe(vigente.Id);
        (encaminhamento.Numero, encaminhamento.EncaminhadoEm).Should().Be((1, _cenario.Relogio.GetUtcNow()));
        await _cenario.Julgamentos.Received(1).PrepararGravacaoAsync(julgamento, Arg.Any<CancellationToken>());
        _cenario.Logger.Registros.Should().BeEmpty();
    }

    [Fact(DisplayName = "O encaminhamento guarda o mesmo instante em que se leu a versão em vigor, para se saber depois qual versão indicou a banca")]
    public async Task EncaminhadoEm_EOInstanteDaLeituraDaVersao()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Vigora(julgamento, Psr);
        _cenario.Relogio.AutoAdvanceAmount = TimeSpan.FromMinutes(1);

        await _cenario.EncaminharAsync(julgamento);

        DateTimeOffset encaminhadoEm = julgamento.Encaminhamentos.Should().ContainSingle().Subject.EncaminhadoEm;
        await _cenario.Processos.Received(1).ObterVersaoVigenteAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _cenario.Processos.Received(1).ObterVersaoVigenteAsync(julgamento.ProcessoSeletivoId, encaminhadoEm, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Repetir o encaminhamento não cria outro")]
    public async Task Repetido_NaoCriaOutro()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Vigora(julgamento, Psr);
        await _cenario.EncaminharAsync(julgamento);
        EncaminhamentoDoRecurso? primeiro = julgamento.EncaminhamentoAtual;
        _cenario.Relogio.Advance(TimeSpan.FromHours(1));

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().ContainSingle().Which.Should().BeSameAs(primeiro);
    }

    [Fact(DisplayName = "O recurso que chega depois da proposta volta à mesma banca em outro encaminhamento, e a proposta antiga não vale para ele")]
    public async Task RecursoDepoisDaProposta_NaoAproveitaAPropostaAntiga()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Vigora(julgamento, ComBancasDeRecurso(Psr, Banca));
        await _cenario.EncaminharAsync(julgamento);
        JulgamentoDecididoDeTeste.Propor(julgamento);
        _cenario.Recorrer(julgamento, Fim, VersaoDoPrazo);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Select(static encaminhamento => (encaminhamento.Numero, encaminhamento.BancaId, encaminhamento.VersaoRegenteId))
            .Should().Equal((1, Banca, VersaoDoPrazo), (2, Banca, VersaoDoPrazo));
        julgamento.PropostaAtual.Should().BeNull();
    }

    [Fact(DisplayName = "O julgamento encaminhado fica com a banca depois da retificação que acrescenta outra, e o recurso de prazo novo só muda a versão")]
    public async Task JaEncaminhado_MantemABancaDepoisDaRetificacao()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Vigora(julgamento, ComBancasDeRecurso(Psr, Banca));
        await _cenario.EncaminharAsync(julgamento);
        Guid versaoDoPrazoNovo = Guid.CreateVersion7();
        _cenario.Vigora(julgamento, ComBancasDeRecurso(Psr, Banca, OutraBanca));
        _cenario.Recorrer(julgamento, Fim.AddDays(5), versaoDoPrazoNovo);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Select(static encaminhamento => (encaminhamento.Numero, encaminhamento.BancaId, encaminhamento.VersaoRegenteId))
            .Should().Equal((1, Banca, VersaoDoPrazo), (2, Banca, versaoDoPrazoNovo));
        _cenario.Logger.Registros.Should().BeEmpty();
    }

    [Fact(DisplayName = "O julgamento seguinte ao decidido vai à banca que o edital indica agora, e não à do anterior")]
    public async Task JulgamentoSeguinte_VaiABancaDoEditalEmVigor()
    {
        JulgamentoDeRecurso decidido = JulgamentoDecididoDeTeste.Da(DecisaoDaClassificacao);
        JulgamentoDeRecurso seguinte = decidido.AbrirSeguinte(_cenario.Relogio.GetUtcNow());
        _cenario.Recorrer(seguinte, Fim, VersaoDoPrazo);
        _cenario.Vigora(seguinte, ComBancasDeRecurso(Psr, OutraBanca));

        await _cenario.EncaminharAsync(seguinte);

        seguinte.Encaminhamentos.Should().ContainSingle().Which.BancaId.Should().Be(OutraBanca);
        decidido.EncaminhamentoAtual?.BancaId.Should().NotBe(OutraBanca);
    }

    [Fact(DisplayName = "A versão que rege é a do último prazo reunido, em qualquer ordem de chegada; com o mesmo fim, a mais nova")]
    public async Task VersaoRegente_EADoUltimoPrazo()
    {
        (Guid antiga, Guid nova) = (Guid.CreateVersion7(Fim), Guid.CreateVersion7(Fim.AddDays(1)));
        JulgamentoDeRecurso julgamento = _cenario.Aberto();
        _cenario.Recorrer(julgamento, Fim.AddDays(5), nova);
        _cenario.Recorrer(julgamento, Fim.AddDays(5), antiga);
        _cenario.Recorrer(julgamento, Fim, Guid.CreateVersion7(Fim.AddDays(9)));
        _cenario.Vigora(julgamento, Psr);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.EncaminhamentoAtual?.VersaoRegenteId.Should().Be(nova);
    }

    [Fact(DisplayName = "O período aberto depois rege mesmo quando termina antes")]
    public async Task PeriodoPosteriorQueTerminaAntes_RegeOJulgamento()
    {
        Guid anterior = Guid.CreateVersion7(Fim);
        Guid posterior = Guid.CreateVersion7(Fim.AddDays(1));
        JulgamentoDeRecurso julgamento = _cenario.Aberto();
        _cenario.Recorrer(julgamento, Fim, Fim.AddDays(10), anterior);
        _cenario.Recorrer(julgamento, Fim.AddDays(1), Fim.AddDays(5), posterior);
        _cenario.Vigora(julgamento, Psr);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.EncaminhamentoAtual?.VersaoRegenteId.Should().Be(posterior);
    }

    [Theory(DisplayName = "Sem banca, ou com duas, o julgamento aguarda sem erro, e o aviso traz só o processo, o julgamento e o motivo")]
    [InlineData(0, "nenhuma banca apta")]
    [InlineData(2, "mais de uma banca apta")]
    public async Task SemUmaBancaSo_AguardaComAviso(int bancas, string motivo)
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Vigora(julgamento, ComBancasDeRecurso(Psr, [.. new[] { Banca, OutraBanca }.Take(bancas)]));

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        ExigirAviso(julgamento, motivo);
    }

    [Fact(DisplayName = "A única banca do recurso, encerrada, não o recebe: o julgamento aguarda e o aviso diz o motivo")]
    public async Task BancaEncerrada_Aguarda()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Vigora(julgamento, ComBancasDeRecurso(Psr, Banca));
        _cenario.Encerradas(Banca);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        ExigirAviso(julgamento, "banca encerrada");
        await _cenario.Julgamentos.DidNotReceive().PrepararGravacaoAsync(Arg.Any<JulgamentoDeRecurso>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Com duas bancas e uma encerrada, o recurso não vai à outra")]
    public async Task DuasBancasUmaEncerrada_NaoVaiAOutra()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Vigora(julgamento, ComBancasDeRecurso(Psr, Banca, OutraBanca));
        _cenario.Encerradas(Banca);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        ExigirAviso(julgamento, "mais de uma banca apta");
    }

    [Fact(DisplayName = "A banca encerrada não ganha encaminhamento novo do julgamento que já estava com ela")]
    public async Task JaEncaminhadoABancaEncerrada_NaoGanhaOutro()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Vigora(julgamento, ComBancasDeRecurso(Psr, Banca));
        await _cenario.EncaminharAsync(julgamento);
        _cenario.Encerradas(Banca);
        _cenario.Recorrer(julgamento, Fim.AddDays(5), Guid.CreateVersion7());

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().ContainSingle();
    }

    [Fact(DisplayName = "A banca do destino é bloqueada antes de se ler se está encerrada, e só então o julgamento é encaminhado")]
    public async Task Destino_BloqueiaLeEEncaminha()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Vigora(julgamento, ComBancasDeRecurso(Psr, Banca));

        await _cenario.EncaminharAsync(julgamento);

        Received.InOrder(() =>
        {
            _ = _cenario.Composicoes.TravarParaDecidirAsync(julgamento.ProcessoSeletivoId, Banca, Arg.Any<CancellationToken>());
            _ = _cenario.Cadastros.ListarEncerradasAsync(
                julgamento.ProcessoSeletivoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _cenario.Julgamentos.PrepararGravacaoAsync(julgamento, Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Sem destino, as bancas possíveis são bloqueadas e o julgamento aguarda")]
    public async Task SemDestino_BloqueiaBancasPossiveisEAguarda()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Vigora(julgamento, ComBancasDeRecurso(Psr, Banca, OutraBanca));

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        await _cenario.Composicoes.Received(1).TravarParaDecidirAsync(julgamento.ProcessoSeletivoId, Banca, Arg.Any<CancellationToken>());
        await _cenario.Composicoes.Received(1).TravarParaDecidirAsync(julgamento.ProcessoSeletivoId, OutraBanca, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "As bancas possíveis são bloqueadas antes da escolha do destino")]
    public async Task BancasPossiveis_BloqueiaAntesDeEscolher()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Vigora(julgamento, ComBancasDeRecurso(Psr, Banca, OutraBanca));
        _cenario.Cadastros.ListarEncerradasAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(_ => { _cenario.Logger.Registros.Should().BeEmpty(); return new HashSet<Guid>(); });

        await _cenario.EncaminharAsync(julgamento);

        await _cenario.Cadastros.Received(1).ListarEncerradasAsync(
            julgamento.ProcessoSeletivoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        ExigirAviso(julgamento, "mais de uma banca apta");
    }

    [Fact(DisplayName = "Sem edital em vigor, o julgamento aguarda sem erro")]
    public async Task SemEditalEmVigor_Aguarda()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        _cenario.Processos.ExisteAsync(julgamento.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns(true);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        ExigirAviso(julgamento, "nenhuma banca apta");
    }

    [Fact(DisplayName = "O edital em vigor que não pode ser lido é erro, para a mensagem se repetir")]
    public async Task EditalIlegivel_Falha()
    {
        JulgamentoDeRecurso julgamento = ComRecurso();
        VersaoConfiguracao ilegivel = VersaoConfiguracao.Abrir(
            julgamento.ProcessoSeletivoId, new([1], "versão que não existe", PerfilCanonicoV1.Instancia.Algoritmo, new string('a', 64)),
            Guid.CreateVersion7(), "usuario-ficticio", PublicadoEm);
        _cenario.Processos.ObterVersaoVigenteAsync(julgamento.ProcessoSeletivoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(ilegivel);

        await _cenario.Awaiting(cenario => cenario.EncaminharAsync(julgamento)).Should().ThrowAsync<InvalidOperationException>();

        julgamento.Encaminhamentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A mensagem do recurso trava o processo antes de ler, abre o julgamento, encaminha e só então grava")]
    public async Task Mensagem_AbreEncaminhaEGravaNoFim()
    {
        JulgamentoDeRecurso emCurso = _cenario.AbertoNoBanco();
        Guid processo = emCurso.ProcessoSeletivoId;
        _cenario.Vigora(emCurso, Psr);
        int encaminhadosAoGravar = 0;
        _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .Returns(1).AndDoes(_ => encaminhadosAoGravar = emCurso.Encaminhamentos.Count);

        await _cenario.ConsumirAsync(processo, _cenario.NoPrazo(emCurso, Fim, VersaoDoPrazo));

        encaminhadosAoGravar.Should().Be(1);
        Received.InOrder(() => ChamadasEmOrdem(processo));
    }

    [Fact(DisplayName = "A mensagem repetida, sem decisão pendente, termina sem ler o edital")]
    public async Task MensagemRepetida_NaoLeOEdital()
    {
        await _cenario.ConsumirAsync(Guid.CreateVersion7());

        await _cenario.Processos.DidNotReceive().ObterVersaoVigenteAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        _cenario.Logger.Registros.Should().BeEmpty();
    }

    [Fact]
    public async Task Mensagem_SemBanca_RegistraAEspera()
    {
        JulgamentoDeRecurso julgamento = _cenario.AbertoNoBanco();
        await _cenario.ConsumirAsync(julgamento.ProcessoSeletivoId, _cenario.NoPrazo(julgamento, Fim, VersaoDoPrazo));
        ExigirAviso(julgamento, "nenhuma banca apta");
        _cenario.Logger.Registros[0].Mensagem.Should().Be(
            $"Recurso sem encaminhamento no processo {julgamento.ProcessoSeletivoId}: o julgamento {julgamento.Id} aguarda banca, nenhuma banca apta");
    }

    private void ChamadasEmOrdem(Guid processo)
    {
        _ = _cenario.Processos.TravarParaLeituraAsync(processo, Arg.Any<CancellationToken>());
        _ = _cenario.Julgamentos.ListarDecisoesSemJulgamentoAsync(processo, Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        _ = _cenario.Processos.ObterVersaoVigenteAsync(processo, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        _ = _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private JulgamentoDeRecurso ComRecurso()
    {
        JulgamentoDeRecurso julgamento = _cenario.Aberto();
        _cenario.Recorrer(julgamento, Fim, VersaoDoPrazo);
        return julgamento;
    }

    private void ExigirAviso(JulgamentoDeRecurso julgamento, string motivo)
    {
        RegistroDeLog aviso = _cenario.Logger.Registros.Should().ContainSingle().Subject;
        aviso.Nivel.Should().Be(LogLevel.Warning);
        aviso.Propriedades.Where(static propriedade => propriedade.Key != "{OriginalFormat}").Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["ProcessoSeletivoId"] = julgamento.ProcessoSeletivoId,
            ["JulgamentoId"] = julgamento.Id,
            ["Motivo"] = motivo,
        });
    }

    private static Guid BancaDoResultadoFinal(VersaoConfiguracao versao) => new EnvelopeCodec().Reidratar(versao).ValorEsperado().Configuracao
        .Cronograma.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas)
        .Single(static banca => banca.Chave.Valor == ChaveDaBancaDeRecursos).Id;
}

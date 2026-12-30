namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Events;

public sealed class AvisoDaSessaoDoParticipanteTests : IDisposable
{
    private readonly CenarioDoAvisoDaSessao _cenario = new();

    [Fact(DisplayName = "O agendamento registra um pedido para o e-mail da inscrição e devolve só a referência a entregar")]
    public async Task Avisar_SessaoAgendada_RegistraOPedidoEDevolveAReferencia()
    {
        IReadOnlyList<EntregarEmail> entregas = await _cenario.AvisarAsync();

        EnviarEmail pedido = _cenario.Pedidos.Pendentes.Values.Single();
        pedido.MensagemId.Should().Be(_cenario.PedidoDoAvisoAtual());
        pedido.Destinatario.Should().Be(CenarioDoAvisoDaSessao.Endereco);
        pedido.Assunto.Should().Be("Uni+: sua entrevista foi agendada");
        pedido.Finalidade.Should().Be("selecao.sessao-agendada");
        pedido.CorpoTexto.Should().Contain($"Processo seletivo: {CenarioDoAvisoDaSessao.Processo}").And.Contain(CenarioDoAvisoDaSessao.Agendamentos);
        entregas.Should().Equal(new EntregarEmail(pedido.MensagemId, pedido.Finalidade));
    }

    [Fact(DisplayName = "A sessão é travada antes de se ler o estado que o aviso informa")]
    public async Task Avisar_Sempre_TravaASessaoAntesDeLer()
    {
        await _cenario.AvisarAsync();

        Received.InOrder(() =>
        {
            _ = _cenario.Agenda.ObterSessaoDaParticipacaoAsync(_cenario.Participacao.ParticipacaoId, Arg.Any<CancellationToken>());
            _ = _cenario.Agenda.TravarSessoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), _cenario.Banca.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = _cenario.Agenda.ObterParaAvisarAsync(_cenario.Participacao.ParticipacaoId, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Avisar_MesmoEventoDuasVezes_DeixaUmPedidoSo()
    {
        SessaoDoParticipanteDefinidaEvent evento = _cenario.Evento();
        await _cenario.AvisarAsync(evento);

        IReadOnlyList<EntregarEmail> segunda = await _cenario.AvisarAsync(evento);

        segunda.Should().BeEmpty();
        _cenario.Pedidos.Pendentes.Should().ContainSingle();
        _cenario.Pedidos.Cancelados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Alteração antes do envio deixa pendente só o e-mail de alteração")]
    public async Task Avisar_AlteracaoAntesDoEnvio_DeixaSoOPedidoDaAlteracao()
    {
        await _cenario.AvisarAsync();
        Guid doAgendamento = _cenario.PedidoDoAvisoAtual();
        _cenario.Alterar();

        await _cenario.AvisarAsync();

        _cenario.Pedidos.Cancelados.Should().Equal(doAgendamento);
        _cenario.Pedidos.Pendentes.Keys.Should().Equal(_cenario.PedidoDoAvisoAtual());
        _cenario.Pedidos.Pendentes.Values.Single().Assunto.Should().Be("Uni+: sua entrevista foi alterada");
        _cenario.Pedidos.Pendentes.Values.Single().Finalidade.Should().Be("selecao.sessao-alterada");
    }

    [Fact]
    public async Task Avisar_RemarcacaoReentregue_InformaOHorarioNovoUmaSoVez()
    {
        await _cenario.AvisarAsync();
        string anterior = _cenario.Pedidos.Pendentes.Values.Single().CorpoTexto;
        _cenario.Alterar();
        SessaoDoParticipanteDefinidaEvent evento = _cenario.Evento();

        (await _cenario.AvisarAsync(evento)).Should().ContainSingle();
        (await _cenario.AvisarAsync(evento)).Should().BeEmpty();

        EnviarEmail novo = _cenario.Pedidos.Pendentes.Values.Should().ContainSingle().Which;
        novo.CorpoTexto.Should().Contain(CenarioDoAvisoDaSessao.Agendamentos).And.NotBe(anterior);
        novo.CorpoTexto.Split('\n').Single(linha => linha.StartsWith("Horário:", StringComparison.Ordinal))
            .Should().NotBe(anterior.Split('\n').Single(linha => linha.StartsWith("Horário:", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Avisar_ToleranciaConfiguradaNaMarcacao_UsaOValorHistorico()
    {
        _cenario.DefinirTolerancia(8, _cenario.Participacao.Sessao.AgendadaEm);
        _cenario.DefinirTolerancia(21, _cenario.Participacao.Sessao.AgendadaEm.AddMinutes(1));

        await _cenario.AvisarAsync();

        EnviarEmail aviso = _cenario.Pedidos.Pendentes.Values.Single();
        aviso.CorpoTexto.Should().Contain("Tolerância de atraso: até 8 minutos").And.NotContain("21 minutos");
        aviso.CorpoHtml.Should().Contain("Tolerância de atraso: até 8 minutos").And.NotContain("21 minutos");
    }

    [Fact]
    public async Task Avisar_FalhaAoGravar_ReentregaRegistraUmaSoVez()
    {
        _cenario.Pedidos.FalhaAoRegistrar = new TimeoutException();
        SessaoDoParticipanteDefinidaEvent evento = _cenario.Evento();
        Func<Task> avisar = () => _cenario.AvisarAsync(evento);

        await avisar.Should().ThrowAsync<TimeoutException>();
        _cenario.Pedidos.Pendentes.Should().BeEmpty();

        _cenario.Pedidos.FalhaAoRegistrar = null;
        (await _cenario.AvisarAsync(evento)).Should().ContainSingle();
        (await _cenario.AvisarAsync(evento)).Should().BeEmpty();
        _cenario.Pedidos.Pendentes.Should().ContainSingle();
    }

    [Fact]
    public async Task Avisar_DuasTrocasSeguidas_DeixaSoOUltimoPedido()
    {
        await _cenario.AvisarAsync();
        _cenario.Alterar();
        await _cenario.AvisarAsync();
        _cenario.Alterar();

        await _cenario.AvisarAsync();

        _cenario.Pedidos.Pendentes.Keys.Should().Equal(_cenario.PedidoDoAvisoAtual());
        _cenario.Pedidos.Cancelados.Should().HaveCount(2);
    }

    [Fact(DisplayName = "O evento de um estado já substituído não envia nem cancela: quem avisa é o evento do estado atual")]
    public async Task Avisar_EventoDeNumeroAnterior_NaoFazNada()
    {
        SessaoDoParticipanteDefinidaEvent doAgendamento = _cenario.Evento();
        _cenario.Alterar();

        (await _cenario.AvisarAsync(doAgendamento)).Should().BeEmpty();

        _cenario.Pedidos.Pendentes.Should().BeEmpty();
        _cenario.Pedidos.Cancelados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem foi para outra sessão recebe só o aviso dela, e o pendente da anterior é cancelado")]
    public async Task Avisar_PessoaRemarcada_CancelaOPedidoDaParticipacaoAnterior()
    {
        await _cenario.AvisarAsync();
        Guid daAnterior = _cenario.PedidoDoAvisoAtual();
        _cenario.Remarcar();

        await _cenario.AvisarAsync();

        _cenario.Pedidos.Cancelados.Should().Equal(daAnterior);
        _cenario.Pedidos.Pendentes.Keys.Should().Equal(_cenario.PedidoDoAvisoAtual());
        _cenario.Pedidos.Pendentes.Values.Single().Assunto.Should().Be("Uni+: sua entrevista foi alterada");
        _cenario.Pedidos.Pendentes.Values.Single().Finalidade.Should().Be("selecao.sessao-alterada");
    }

    [Fact]
    public async Task Avisar_ParticipacaoSubstituida_NaoEnvia()
    {
        _cenario.Participacao = _cenario.Participacao with { Vigente = false };

        (await _cenario.AvisarAsync()).Should().BeEmpty();

        _cenario.Pedidos.Pendentes.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Avisar_SemPaginaDeAgendamentos_CancelaAnteriorERegistraAviso(string endereco)
    {
        await _cenario.AvisarAsync();
        _cenario.Alterar();
        _cenario.Opcoes.EnderecoDosAgendamentos = endereco;
        (await _cenario.AvisarAsync()).Should().BeEmpty();
        _cenario.Pedidos.Pendentes.Should().BeEmpty();
        _cenario.Pedidos.Cancelados.Should().ContainSingle();
        _cenario.SemPaginaDeAgendamentos.Should().Be(1);
        _cenario.RegistroDoAviso.Registros.Should().ContainSingle().Which.Nivel.Should().Be(LogLevel.Warning);
        _cenario.RegistroDoAviso.Registros[0].Mensagem.Should().Contain("Selecao:AvisoDaSessao:EnderecoDosAgendamentos");
        _cenario.RegistroDoAviso.Registros[0].Propriedades["ProcessoSeletivoId"].Should().Be(_cenario.Participacao.Sessao.ProcessoSeletivoId);
    }

    [Theory(DisplayName = "Sem endereço válido nada é enviado, o pedido anterior é cancelado e o registro leva só a participação")]
    [InlineData(null)]
    [InlineData("\"\"")]
    [InlineData("\"endereco-sem-arroba\"")]
    [InlineData("42")]
    public async Task Avisar_SemEnderecoValido_CancelaERegistraSoAParticipacao(string? resposta)
    {
        await _cenario.AvisarAsync();
        _cenario.Alterar();
        _cenario.InformarEmail(resposta is null ? null : JsonSerializer.Deserialize<JsonElement>(resposta));

        (await _cenario.AvisarAsync()).Should().BeEmpty();

        _cenario.Pedidos.Pendentes.Should().BeEmpty();
        _cenario.SemEndereco.Should().Be(1);
        _cenario.Registro.Registros.Should().ContainSingle().Which.Nivel.Should().Be(LogLevel.Warning);
        _cenario.Registro.Registros[0].Propriedades.Keys.Should().BeEquivalentTo("ParticipacaoId", "{OriginalFormat}");
        _cenario.Registro.Registros[0].Mensagem.Should().NotContain("endereco-sem-arroba");
    }

    [Fact]
    public async Task Avisar_ParticipacaoInexistente_FalhaSemEnviar()
    {
        _cenario.Agenda.ObterSessaoDaParticipacaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Domain.AgendaDasBancas.SessaoDaParticipacao?)null);

        Func<Task> avisar = () => _cenario.AvisarAsync();

        await avisar.Should().ThrowAsync<InvalidOperationException>();
        _cenario.Pedidos.Pendentes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Assunto, texto e HTML não trazem o nome da etapa da banca, o local nem o link da sala")]
    public async Task Avisar_BancaELinkNoEdital_NaoEntramNaMensagem()
    {
        await _cenario.AvisarAsync();

        EnviarEmail pedido = _cenario.Pedidos.Pendentes.Values.Single();
        string mensagem = $"{pedido.Assunto}\n{pedido.CorpoTexto}\n{pedido.CorpoHtml}";
        mensagem.Should().NotContain(_cenario.Banca.Etapa.Nome)
            .And.NotContain(CenarioDaAgendaDeTeste.LinkDaEntrevista).And.NotContain(CenarioDaAgendaDeTeste.LinkDaDiscussao)
            .And.NotContain("salas.example.org").And.NotContain("meet.google.com").And.NotContain(CenarioDaAgendaDeTeste.LocalDoEdital);
    }

    [Fact(DisplayName = "A mensagem da fila leva a participação, o número, a causa do aviso e o instante")]
    public void Evento_NaFila_NaoLevaDadoDaPessoaNemDaSessao() =>
        JsonSerializer.SerializeToElement(_cenario.Evento()).EnumerateObject().Select(static campo => campo.Name)
            .Should().BeEquivalentTo("ParticipacaoId", "NumeroDoAviso", "EhAlteracao", "OccurredOn", "EventId");

    public void Dispose() => _cenario.Dispose();
}

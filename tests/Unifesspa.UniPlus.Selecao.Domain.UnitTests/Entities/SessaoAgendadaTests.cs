namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class SessaoAgendadaTests
{
    [Fact]
    public void MarcadaPeloSistema_SessaoMarcadaPorPessoa_RetornaFalso()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        sessao.MarcadaPeloSistema.Should().BeFalse();
    }

    [Fact]
    public void MarcadaPeloSistema_SessaoMarcadaPeloSistema_RetornaVerdadeiro()
    {
        AgendamentoConferido conferido = new SessaoAgendadaBuilder().Conferir().Value!;
        SessaoAgendada sessao = SessaoAgendada.Agendar(conferido, null, null).Sessao;
        sessao.MarcadaPeloSistema.Should().BeTrue();
    }

    [Fact]
    public void MarcadaPeloSistema_HorarioRemarcadoPorPessoa_RetornaFalso()
    {
        AgendamentoConferido conferido = new SessaoAgendadaBuilder().Conferir().Value!;
        SessaoAgendada sessao = SessaoAgendada.Agendar(conferido, null, null).Sessao;
        SessaoPedida pedida = new SessaoAgendadaBuilder().Das(Inicio.AddHours(1), Termino.AddHours(1)).Pedida();
        AlteracaoConferida alteracao = sessao.ConferirAlteracao(pedida, RegrasCompletas, SemRegistro, [], Agora).Value!;
        sessao.Alterar(alteracao, null, Autor, []);
        sessao.MarcadaPeloSistema.Should().BeFalse();
        (sessao.AgendadaPorEmissor, sessao.AgendadaPorContaId).Should().Be((null, null));
    }

    [Fact]
    public void MarcadaPeloSistema_LocalAlteradoPorPessoa_ContinuaVerdadeiro()
    {
        AgendamentoConferido conferido = new SessaoAgendadaBuilder().Presencial().Conferir().Value!;
        SessaoAgendada sessao = SessaoAgendada.Agendar(conferido, null, null).Sessao;
        SessaoPedida pedida = new SessaoAgendadaBuilder().ComLocal("Sala 9").Pedida();
        AlteracaoConferida alteracao = sessao.ConferirAlteracao(pedida, RegrasCompletas, SemRegistro, [], Agora).Value!;
        sessao.Alterar(alteracao, null, Autor, []);
        sessao.MarcadaPeloSistema.Should().BeTrue();
    }

    [Fact]
    public void Agendar_PeloSistema_GravaAutoriaNulaNaSessaoENaParticipacao()
    {
        AgendamentoConferido conferido = new SessaoAgendadaBuilder().Conferir().Value!;
        (SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes) = SessaoAgendada.Agendar(conferido, null, null);
        (sessao.AgendadaPorEmissor, sessao.AgendadaPorContaId).Should().Be((null, null));
        ParticipanteDaSessao participante = participantes.Should().ContainSingle().Which;
        (participante.IncluidaPorEmissor, participante.IncluidaPorContaId).Should().Be((null, null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Agendar_ComOuSemPessoa_EmiteAvisoDaParticipacao(bool comPessoa)
    {
        AgendamentoConferido conferido = new SessaoAgendadaBuilder().Conferir().Value!;
        PessoaDaBanca? autor = comPessoa ? Autor : null;
        (SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes) = SessaoAgendada.Agendar(conferido, null, autor);
        SessaoDoParticipanteDefinidaEvent aviso = sessao.DomainEvents.OfType<SessaoDoParticipanteDefinidaEvent>().Should().ContainSingle().Which;
        aviso.Should().BeEquivalentTo(new SessaoDoParticipanteDefinidaEvent(participantes[0].Id, 1, false, Agora),
            static opcoes => opcoes.Excluding(static evento => evento.EventId));
    }

    [Fact]
    public void Agendar_RemarcacaoSemPessoa_RecusaAntesDeAlterarASessaoDeOrigem()
    {
        (SessaoAgendada origem, AvaliacaoNaAgenda avaliacao) = ComPessoa();
        AgendamentoConferido conferido = new SessaoAgendadaBuilder().Com(avaliacao).Conferir().Value!;
        FluentActions.Invoking(() => SessaoAgendada.Agendar(conferido, null, null)).Should().Throw<ArgumentNullException>();
        origem.VersaoDaSessao.Should().Be(1);
    }

    [Fact]
    public void Agendar_Presencial_GravaOsDadosEmUtcEComecaOsNumeros()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial($"  {Local}  ").Build();
        (sessao.ProcessoSeletivoId, sessao.BancaId, sessao.ChamadaId).Should().Be((Banca.ProcessoSeletivoId, Banca.BancaId, Banca.ChamadaId));
        (sessao.Forma, sessao.Local, sessao.LinkDaEntrevista, sessao.LinkDaDiscussao).Should().Be((FormaDaSessao.Presencial, Local, null, null));
        (sessao.VersaoDaSessao, sessao.NumeroDoAviso, sessao.NumeroDaUltimaAlteracao).Should().Be((1, 1, 0));
        (sessao.AgendadaPorEmissor, sessao.AgendadaPorContaId, sessao.AgendadaEm).Should().Be((Autor.Emissor, Autor.ContaId, Agora));
        (sessao.IniciaEm, sessao.IniciaEm.Offset, sessao.TerminaEm).Should().Be((Inicio, TimeSpan.Zero, Termino));
    }

    [Fact]
    public void Agendar_Videoconferencia_FicaSemLocalESemLinks()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        (sessao.Forma, sessao.Local, sessao.LinkDaEntrevista, sessao.LinkDaDiscussao).Should().Be((FormaDaSessao.Videoconferencia, null, null, null));
    }

    [Fact]
    public void Agendar_VersaoDaConfiguracao_EADasRegrasDaChamada()
    {
        AvaliacaoNaAgenda avaliacao = Avaliacao();
        SessaoAgendadaBuilder cenario = new();
        RegrasDaChamada regras = cenario.Regras();
        AgendamentoConferido conferido = SessaoAgendada.ConferirAgendamento(
            Banca, cenario.Pedida(), SemMotivo([Pedido(avaliacao)]), [avaliacao], regras, [], Agora).Value!;
        SessaoAgendada.Agendar(conferido, null, Autor).Sessao.VersaoConfiguracaoId.Should().Be(regras.VersaoConfiguracaoId);
    }

    [Fact]
    public void Agendar_DuasPessoas_CriaUmaParticipacaoParaCadaAvaliacao()
    {
        AvaliacaoNaAgenda[] avaliacoes = [Avaliacao(), Avaliacao()];
        (SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes) = new SessaoAgendadaBuilder().Presencial().Com(avaliacoes).Agendar();
        participantes.Select(participante => participante.AvaliacaoId).Should().Equal(avaliacoes.Select(avaliacao => avaliacao.AvaliacaoId));
        participantes.Should().OnlyContain(participante => participante.SessaoId == sessao.Id && participante.ParticipacaoAnteriorId == null
            && participante.IncluidaPorContaId == Autor.ContaId && participante.IncluidaPorEmissor == Autor.Emissor && participante.IncluidaEm == Agora);
    }

    [Fact]
    public void Agendar_QuemJaTemSessao_CitaAParticipacaoAnteriorEAumentaAVersaoDaOrigem()
    {
        (SessaoAgendada origem, AvaliacaoNaAgenda avaliacao) = ComPessoa();
        (SessaoAgendada nova, IReadOnlyList<ParticipanteDaSessao> participantes) = new SessaoAgendadaBuilder().Com(avaliacao).Agendar();
        participantes.Should().ContainSingle().Which.ParticipacaoAnteriorId.Should().Be(avaliacao.ParticipacaoVigente!.ParticipacaoId);
        (origem.VersaoDaSessao, origem.NumeroDoAviso, nova.VersaoDaSessao).Should().Be((2, 1, 1));
    }

    [Fact]
    public void Incluir_PessoasDaMesmaOrigem_AumentaUmaVezAVersaoDeCadaSessaoEMantemOAviso()
    {
        AvaliacaoNaAgenda[] avaliacoes = [Avaliacao(), Avaliacao()];
        (SessaoAgendada origem, IReadOnlyList<ParticipanteDaSessao> saem) = new SessaoAgendadaBuilder().Presencial().Com(avaliacoes).Agendar();
        AvaliacaoNaAgenda[] comSessao = [.. avaliacoes.Select((avaliacao, i) => avaliacao with { ParticipacaoVigente = new(saem[i].Id, origem) })];
        SessaoAgendada destino = new SessaoAgendadaBuilder().Presencial().Build();
        InclusaoConferida conferida = destino.ConferirInclusao(SemMotivo([.. comSessao.Select(Pedido)]), comSessao, RegrasCompletas, [], [], Agora).Value!;
        destino.Incluir(conferida, null, Autor).Select(entra => entra.ParticipacaoAnteriorId).Should().Equal(saem.Select(sai => (Guid?)sai.Id));
        (origem.VersaoDaSessao, destino.VersaoDaSessao, destino.NumeroDoAviso, destino.NumeroDaUltimaAlteracao).Should().Be((2, 2, 1, 0));
    }

    [Fact]
    public void Incluir_AMesmaConferenciaDuasVezes_LancaPorErroDeProgramacao()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        AvaliacaoNaAgenda avaliacao = Avaliacao();
        InclusaoConferida conferida = sessao.ConferirInclusao(SemMotivo([Pedido(avaliacao)]), [avaliacao], RegrasCompletas, [], [], Agora).Value!;
        sessao.Incluir(conferida, null, Autor);
        FluentActions.Invoking(() => sessao.Incluir(conferida, null, Autor)).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Vigentes_PessoaQuePassouAOutraSessao_ValeSoAUltima()
    {
        AvaliacaoNaAgenda avaliacao = Avaliacao();
        (SessaoAgendada origem, IReadOnlyList<ParticipanteDaSessao> primeiras) = new SessaoAgendadaBuilder().Com(avaliacao).Agendar();
        AvaliacaoNaAgenda comSessao = avaliacao with { ParticipacaoVigente = new(primeiras[0].Id, origem) };
        IReadOnlyList<ParticipanteDaSessao> segundas = new SessaoAgendadaBuilder().Com(comSessao).Agendar().Participantes;
        IReadOnlyList<ParticipanteDaSessao> deOutraPessoa = new SessaoAgendadaBuilder().Agendar().Participantes;
        ParticipacaoVigente.Entre(new[] { primeiras[0], segundas[0], deOutraPessoa[0] }.AsQueryable()).Should().Equal(segundas[0], deOutraPessoa[0]);
    }

    private static (SessaoAgendada Sessao, AvaliacaoNaAgenda Avaliacao) ComPessoa()
    {
        AvaliacaoNaAgenda avaliacao = Avaliacao();
        (SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes) = new SessaoAgendadaBuilder().Com(avaliacao).Agendar();
        return (sessao, avaliacao with { ParticipacaoVigente = new(participantes[0].Id, sessao) });
    }
}

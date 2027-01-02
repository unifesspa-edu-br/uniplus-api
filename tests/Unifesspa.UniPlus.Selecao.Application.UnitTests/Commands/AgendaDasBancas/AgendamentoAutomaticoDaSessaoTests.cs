namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;

public sealed class AgendamentoAutomaticoDaSessaoTests
{
    [Fact]
    public void AgendarAutomaticamente_Videoconferencia_IncluiAutoriaVaziaEAsMensagens()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        ParticipantePedido pessoa = cenario.NovaPessoa();
        SessaoAgendada? sessao = null;
        cenario.Agenda.When(a => a.Adicionar(Arg.Any<SessaoAgendada>(), Arg.Any<IReadOnlyCollection<ParticipanteDaSessao>>()))
            .Do(c => sessao = c.Arg<SessaoAgendada>());
        IReadOnlyList<object> mensagens = Agendar(cenario, pessoa, Inicio);
        sessao.Should().NotBeNull();
        sessao!.AgendadaPorEmissor.Should().BeNull();
        sessao.AgendadaPorContaId.Should().BeNull();
        mensagens.OfType<SessaoDoParticipanteDefinidaEvent>().Should().ContainSingle();
        mensagens.OfType<AtualizarSalasDaSessao>().Should().ContainSingle().Which.SessaoId.Should().Be(sessao.Id);
    }

    [Fact]
    public void AgendarAutomaticamente_HorarioAnteriorAoPrimeiroDia_LancaComCodigoDaRecusa()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        ParticipantePedido pessoa = cenario.NovaPessoa();
        Action agir = () => Agendar(cenario, pessoa, Instante.AddHours(1));
        agir.Should().Throw<InvalidOperationException>().WithMessage($"*{SessaoDaBancaErrorCodes.AntesDoDiaPermitido}*");
    }

    private static IReadOnlyList<object> Agendar(CenarioDaAgendaDeTeste cenario, ParticipantePedido pessoa, DateTimeOffset inicio)
    {
        AgendamentoDaSessao servico = new(cenario.SobTrava(), cenario.Agenda, cenario.Chamadas(),
            new(cenario.Cadastros, cenario.Configuracoes()), new(cenario.Unidade));
        PrimeiroDiaPermitido dia = PrimeiroDiaPermitido.DepoisDoEnvio(Inicio.AddDays(-1), TimeZoneInfo.Utc);
        RegrasDaChamada regras = new(cenario.VersaoDaChamada.Id, FormaDaSessao.Videoconferencia, dia, new(cenario.ComposicaoCompleta(), null));
        AvaliacaoNaAgenda avaliacao = new(cenario.AvaliacaoDe(pessoa), pessoa.ConvocacaoId, cenario.Banca.BancaId, cenario.Banca.ChamadaId, null);
        return servico.AgendarAutomaticamente(cenario.Banca, new(new(inicio, inicio.AddHours(1)), null), avaliacao, regras, Instante);
    }
}

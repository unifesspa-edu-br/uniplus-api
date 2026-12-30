namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;

/// <summary>Os comandos da agenda pedem o aviso das pessoas só quando a mudança é gravada.</summary>
public sealed class AvisosNaGravacaoDaAgendaTests
{
    [Fact]
    public async Task Handle_Agendamento_PedeUmAvisoPorPessoa()
    {
        CenarioDaAgendaDeTeste cenario = new();

        (await cenario.AgendarAsync(Presencial, cenario.NovaPessoa(), cenario.NovaPessoa())).IsSuccess.Should().BeTrue();

        Avisos(cenario).Should().HaveCount(2).And.OnlyContain(aviso => aviso.NumeroDoAviso == 1);
        Avisos(cenario).Select(static aviso => aviso.ParticipacaoId).Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "A alteração avisa quem está na sessão, lido depois de a sessão ser travada")]
    public async Task Handle_Alteracao_PedeOAvisoDasParticipacoesVigentes()
    {
        CenarioDaAgendaDeTeste cenario = new();
        (SessaoAgendada sessao, ParticipantePedido pessoa) = cenario.NovaSessao();

        (await cenario.AlterarAsync(sessao, Presencial with { Termino = Termino.AddHours(1) })).IsSuccess.Should().BeTrue();

        Avisos(cenario).Select(static aviso => (aviso.ParticipacaoId, aviso.NumeroDoAviso)).Should().Equal((pessoa.ParticipacaoAnteriorId!.Value, 2));
        Received.InOrder(() =>
        {
            _ = cenario.Agenda.TravarSessoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), cenario.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = cenario.Agenda.ListarParticipacoesVigentesAsync(sessao.Id, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_Inclusao_PedeSoOAvisoDeQuemEntrou()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;

        (await cenario.IncluirAsync(sessao, cenario.NovaPessoa())).IsSuccess.Should().BeTrue();

        Avisos(cenario).Should().ContainSingle().Which.NumeroDoAviso.Should().Be(1);
    }

    [Theory(DisplayName = "Quem perde a disputa pela gravação não pede aviso algum")]
    [InlineData("agendar")]
    [InlineData("alterar")]
    [InlineData("incluir")]
    public async Task Handle_DisputaPerdida_NaoDevolveMensagem(string operacao)
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;
        ParticipantePedido pessoa = cenario.NovaPessoa();
        cenario.FalharAoGravar(new DbUpdateConcurrencyException());

        Result<SessaoDaBancaGravadaDto> resultado = await (operacao switch
        {
            "agendar" => cenario.AgendarAsync(Presencial, pessoa),
            "alterar" => cenario.AlterarAsync(sessao, Presencial with { Termino = Termino.AddHours(1) }),
            _ => cenario.IncluirAsync(sessao, pessoa),
        });

        resultado.IsFailure.Should().BeTrue();
        cenario.Mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_Recusa_NaoDevolveMensagem()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;

        (await cenario.AlterarAsync(sessao, Presencial)).IsFailure.Should().BeTrue();

        cenario.Mensagens.Should().BeEmpty();
    }

    private static IReadOnlyList<SessaoDoParticipanteDefinidaEvent> Avisos(CenarioDaAgendaDeTeste cenario) =>
        [.. cenario.Mensagens.Cast<SessaoDoParticipanteDefinidaEvent>()];
}

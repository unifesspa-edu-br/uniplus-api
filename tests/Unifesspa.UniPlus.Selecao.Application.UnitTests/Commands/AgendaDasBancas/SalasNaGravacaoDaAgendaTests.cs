namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;

public sealed class SalasNaGravacaoDaAgendaTests
{
    [Fact]
    public async Task Agendar_Videoconferencia_PedeAsSalasDaSessao()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        Result<SessaoDaBancaGravadaDto> resultado = await cenario.AgendarAsync(Videoconferencia, cenario.NovaPessoa());
        resultado.IsSuccess.Should().BeTrue();
        Pedidos(cenario).Should().ContainSingle().Which.SessaoId.Should().Be(resultado.Value!.Id);
    }

    [Fact]
    public async Task Agendar_Presencial_NaoPedeSalas()
    {
        CenarioDaAgendaDeTeste cenario = new();
        (await cenario.AgendarAsync(Presencial, cenario.NovaPessoa())).IsSuccess.Should().BeTrue();
        Pedidos(cenario).Should().BeEmpty();
    }

    [Fact]
    public async Task Alterar_PeriodoDaVideoconferencia_PedeAsSalas()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        (await cenario.AlterarAsync(sessao, Videoconferencia with { Termino = Termino.AddHours(1) })).IsSuccess.Should().BeTrue();
        Pedidos(cenario).Should().ContainSingle().Which.SessaoId.Should().Be(sessao.Id);
        sessao.Salas.Should().NotBeNull();
    }

    [Fact]
    public async Task Alterar_SomenteLocal_NaoPedeSalas()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;
        (await cenario.AlterarAsync(sessao, Presencial with { Local = "Outra sala" })).IsSuccess.Should().BeTrue();
        Pedidos(cenario).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Incluir_SessaoSemSalasOuCancelada_PedeAsSalas(bool cancelada)
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        cenario.Agenda.ListarConvocacoesQueJaParticiparamAsync(sessao.Id, Arg.Any<CancellationToken>()).Returns([]);
        if (cancelada) { sessao.AtualizarSalas(true); sessao.AtualizarSalas(false); }
        (await cenario.IncluirAsync(sessao, cenario.NovaPessoa())).IsSuccess.Should().BeTrue();
        Pedidos(cenario).Should().ContainSingle().Which.SessaoId.Should().Be(sessao.Id);
        sessao.Salas!.Entrevista.Situacao.Should().Be(SituacaoDaSala.PorCriar);
    }

    [Fact]
    public async Task Incluir_SalasEmCriacao_NaoPedeNovamente()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        cenario.Agenda.ListarConvocacoesQueJaParticiparamAsync(sessao.Id, Arg.Any<CancellationToken>()).Returns([]);
        sessao.AtualizarSalas(true);
        (await cenario.IncluirAsync(sessao, cenario.NovaPessoa())).IsSuccess.Should().BeTrue();
        Pedidos(cenario).Should().BeEmpty();
        sessao.Salas!.Revisao.Should().Be(1);
    }

    [Theory]
    [InlineData(SituacaoDaSala.PorCriar, false)]
    [InlineData(SituacaoDaSala.AguardandoConferencia, false)]
    [InlineData(SituacaoDaSala.Configurando, false)]
    [InlineData(SituacaoDaSala.Pronta, false)]
    [InlineData(SituacaoDaSala.NaoCriada, true)]
    [InlineData(SituacaoDaSala.PorCancelar, true)]
    [InlineData(SituacaoDaSala.Cancelada, true)]
    [InlineData(SituacaoDaSala.LinkInformado, false)]
    public void Incluir_SituacaoDeUmaSala_PedeSomenteQuandoNaoCriada(SituacaoDaSala situacao, bool pedido)
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        sessao.AtualizarSalas(true);
        PrepararSituacao(sessao.Salas!.Discussao, situacao);
        List<object> mensagens = [];
        Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.PedidosDeAtualizacaoDasSalas.PedirNaInclusao(sessao, mensagens);
        mensagens.OfType<AtualizarSalasDaSessao>().Count().Should().Be(pedido ? 1 : 0);
    }

    private static void PrepararSituacao(SalaDaSessao sala, SituacaoDaSala situacao)
    {
        if (situacao == SituacaoDaSala.NaoCriada) { sala.FalhaDefinitiva(Instante); return; }
        if (situacao == SituacaoDaSala.LinkInformado) { sala.InformarLink(); return; }
        if (situacao == SituacaoDaSala.Cancelada) { sala.Cancelar(); return; }
        if (situacao == SituacaoDaSala.PorCriar) return;
        sala.ReservarEvento("evento");
        if (situacao == SituacaoDaSala.PorCancelar) { sala.Cancelar(); return; }
        sala.EventoCriado();
        if (situacao == SituacaoDaSala.AguardandoConferencia) return;
        sala.ConferenciaDisponivel("sala");
        if (situacao == SituacaoDaSala.Pronta) sala.RegistrarConfiguracao(true, true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Agendar_Transferencia_AtualizaOrigemSomenteSeEsvaziou(bool permanecePessoa)
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        (SessaoAgendada origem, ParticipantePedido pessoa) = cenario.NovaSessao(Videoconferencia);
        origem.AtualizarSalas(true);
        if (permanecePessoa) cenario.Agenda.ListarParticipacoesVigentesAsync(origem.Id, Arg.Any<CancellationToken>())
            .Returns([pessoa.ParticipacaoAnteriorId!.Value, Guid.NewGuid()]);
        (await cenario.AgendarAsync(Videoconferencia, pessoa)).IsSuccess.Should().BeTrue();
        Pedidos(cenario).Count(p => p.SessaoId == origem.Id).Should().Be(permanecePessoa ? 0 : 1);
        origem.Salas!.Entrevista.Situacao.Should().Be(permanecePessoa ? SituacaoDaSala.PorCriar : SituacaoDaSala.Cancelada);
    }

    [Fact]
    public async Task Incluir_TransferenciaQueEsvaziaOrigem_PedeAsSalasDaOrigem()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada destino = cenario.NovaSessao(Videoconferencia).Sessao;
        cenario.Agenda.ListarConvocacoesQueJaParticiparamAsync(destino.Id, Arg.Any<CancellationToken>()).Returns([]);
        (SessaoAgendada origem, ParticipantePedido pessoa) = cenario.NovaSessao(Videoconferencia);
        origem.AtualizarSalas(true);
        (await cenario.IncluirAsync(destino, pessoa)).IsSuccess.Should().BeTrue();
        Pedidos(cenario).Select(p => p.SessaoId).Should().BeEquivalentTo([origem.Id, destino.Id]);
    }

    [Theory]
    [InlineData("agendar")]
    [InlineData("alterar")]
    [InlineData("incluir")]
    public async Task Gravar_DisputaPerdida_NaoDevolvePedido(string ato)
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        cenario.Agenda.ListarConvocacoesQueJaParticiparamAsync(sessao.Id, Arg.Any<CancellationToken>()).Returns([]);
        cenario.FalharAoGravar(new DbUpdateConcurrencyException());
        Result<SessaoDaBancaGravadaDto> resultado = await (ato switch
        {
            "agendar" => cenario.AgendarAsync(Videoconferencia, cenario.NovaPessoa()),
            "alterar" => cenario.AlterarAsync(sessao, Videoconferencia with { Termino = Termino.AddHours(1) }),
            _ => cenario.IncluirAsync(sessao, cenario.NovaPessoa()),
        });
        resultado.IsFailure.Should().BeTrue();
        Pedidos(cenario).Should().BeEmpty();
    }

    private static AtualizarSalasDaSessao[] Pedidos(CenarioDaAgendaDeTeste cenario) =>
        [.. cenario.Mensagens.OfType<AtualizarSalasDaSessao>()];
}

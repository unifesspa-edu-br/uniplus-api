namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class SalasNaDefinicaoDosParametrosTests
{
    private readonly CenarioDoCadastroDasBancas _cenario = new();

    [Fact]
    public async Task Definir_GravacaoMudou_ReconfiguraEPublicaCadaSessao()
    {
        CenarioDaAgendaDeTeste agenda = new("VIDEOCONFERENCIA");
        SessaoAgendada primeira = agenda.NovaSessao(CenarioDaAgendaDeTeste.Videoconferencia).Sessao;
        SessaoAgendada segunda = agenda.NovaSessao(CenarioDaAgendaDeTeste.Videoconferencia).Sessao;
        SessaoAgendada vazia = SessaoSemPessoas(agenda);
        primeira.AtualizarSalas(true);
        segunda.AtualizarSalas(true);
        _cenario.Agenda.ListarSessoesFuturasComSalasAsync(_cenario.Processo.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(),
            CenarioDaFormaDeEncaminhamento.Agora, Arg.Any<CancellationToken>()).Returns([primeira, segunda, vazia]);
        (await Definir(false, "\"0\"")).IsSuccess.Should().BeTrue();
        _cenario.MensagensDosParametros.OfType<AtualizarSalasDaSessao>().Select(p => p.SessaoId).Should().Equal(primeira.Id, segunda.Id);
        primeira.Salas!.Revisao.Should().Be(2);
        segunda.Salas!.Revisao.Should().Be(2);
        vazia.Salas!.Revisao.Should().Be(2);
        vazia.Salas.Canceladas.Should().BeTrue();
    }

    private static SessaoAgendada SessaoSemPessoas(CenarioDaAgendaDeTeste agenda)
    {
        SessaoAgendada sessao = agenda.NovaSessao(CenarioDaAgendaDeTeste.Videoconferencia).Sessao;
        sessao.AtualizarSalas(true);
        sessao.AtualizarSalas(false);
        return sessao;
    }

    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    public async Task Definir_PrimeiraEscolhaIgualAoPadrao_NaoConsultaNemPublica(bool? escolha)
    {
        (await Definir(escolha, "\"0\"")).IsSuccess.Should().BeTrue();
        await _cenario.Agenda.DidNotReceiveWithAnyArgs().ListarSessoesFuturasComSalasAsync(default, default!, default, default);
        _cenario.MensagensDosParametros.Should().BeEmpty();
    }

    [Fact]
    public async Task Definir_MesmaEscolhaOuOutrosParametros_NaoConsultaNovamente()
    {
        (await Definir(false, "\"0\"")).IsSuccess.Should().BeTrue();
        _cenario.MensagensDosParametros.Clear();
        (await Definir(false, "\"1\"", 1, 2, 3)).IsSuccess.Should().BeTrue();
        (await Definir(false, "\"2\"", 1, 2, 3)).IsSuccess.Should().BeTrue();
        await _cenario.Agenda.Received(1).ListarSessoesFuturasComSalasAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        _cenario.MensagensDosParametros.Should().BeEmpty();
    }

    private Task<Unifesspa.UniPlus.Kernel.Results.Result<Unifesspa.UniPlus.Selecao.Domain.ValueObjects.RevisaoDoRegistro>> Definir(
        bool? escolha, string etag, int? pessoa = null, int? banca = null, int? antecedencia = null) =>
        _cenario.DefinirParametros(new DefinirParametrosDaEntrevistaCommand(
            new(_cenario.Processo.ProcessoId, _cenario.Processo.FaseId, _cenario.Etapa, _cenario.Hetero),
            20, pessoa, banca, antecedencia, escolha, CenarioDoCadastroDasBancas.Lida(etag)));
}

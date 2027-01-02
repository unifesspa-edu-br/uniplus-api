namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.ConferenciaDaAgendaDeTeste;

public sealed class BancaCompletaNaGravacaoTests
{
    [Fact]
    public async Task Agendar_ComposicaoAtualIncompleta_RecusaSemGravar()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SemDesignacoes(cenario);
        await ConferirSemGravarAsync(cenario, await cenario.AgendarAsync(Presencial, cenario.NovaPessoa()),
            ("inicio", SessaoDaBancaErrorCodes.BancaIncompletaNoHorario));
        await ConferirLeituraAsync(cenario);
    }

    [Fact]
    public async Task Alterar_ComposicaoAtualIncompleta_RecusaSemGravar()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;
        SemDesignacoes(cenario);
        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao,
            Presencial with { Inicio = Inicio.AddHours(1), Termino = Termino.AddHours(1) }),
            ("inicio", SessaoDaBancaErrorCodes.BancaIncompletaNoHorario));
        sessao.IniciaEm.Should().Be(Inicio);
        await ConferirLeituraAsync(cenario);
    }

    [Fact]
    public async Task Incluir_ComposicaoAtualIncompleta_RecusaSemGravar()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;
        SemDesignacoes(cenario);
        await ConferirSemGravarAsync(cenario, await cenario.IncluirAsync(sessao, cenario.NovaPessoa()),
            (null, SessaoDaBancaErrorCodes.BancaIncompletaNoHorario));
        await ConferirLeituraAsync(cenario);
    }

    private static void SemDesignacoes(CenarioDaAgendaDeTeste cenario) =>
        cenario.Composicoes.ObterParaLeituraAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(new ComposicaoDaBanca(cenario.Banca.BancaId, [], []));

    private static async Task ConferirLeituraAsync(CenarioDaAgendaDeTeste cenario) =>
        await cenario.Composicoes.Received(1).ObterParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<Guid>(),
            Arg.Any<Guid?>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
}

namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Events;

public sealed class MarcacaoDasEntrevistasDaAnaliseTests
{
    [Fact]
    public async Task AgendarEspera_DuasPessoas_RespeitaOrdemEHorariosSeguidos()
    {
        CenarioDaMarcacaoDasEntrevistas cenario = new();
        await cenario.PrepararAsync(2);
        cenario.Periodos(TimeSpan.FromMinutes(30), CenarioDaMarcacaoDasEntrevistas.Inicio.AddHours(2));
        ResultadoDaMarcacaoDasEntrevistas resultado = await cenario.MarcarAsync();
        resultado.Quantidade.Should().Be(2);
        cenario.Indicacao.Encaminhamentos.Gravados.Select(static e => e.ConvocacaoId).Should().Equal(cenario.Pessoas.Select(static p => p.Id));
        cenario.Sessoes.Select(static s => s.IniciaEm).Should().Equal(CenarioDaMarcacaoDasEntrevistas.Inicio,
            CenarioDaMarcacaoDasEntrevistas.Inicio.AddMinutes(30));
        resultado.Mensagens.OfType<SessaoDoParticipanteDefinidaEvent>().Select(static e => e.ParticipacaoId)
            .Should().Equal(cenario.Participantes.Select(static p => p.Id));
        resultado.Mensagens.OfType<AtualizarSalasDaSessao>().Select(static p => p.SessaoId).Should().Equal(cenario.Sessoes.Select(static s => s.Id));
        cenario.Sessoes.Should().OnlyContain(static s => s.AgendadaPorEmissor == null && s.AgendadaPorContaId == null);
        cenario.Participantes.Should().OnlyContain(static p => p.IncluidaPorEmissor == null && p.IncluidaPorContaId == null);
    }

    [Fact]
    public async Task AgendarEspera_TresPessoasEDoisHorarios_DeixaATerceiraEsperando()
    {
        CenarioDaMarcacaoDasEntrevistas cenario = new();
        await cenario.PrepararAsync(3);
        cenario.Periodos(TimeSpan.FromMinutes(30), CenarioDaMarcacaoDasEntrevistas.Inicio.AddHours(1));
        ResultadoDaMarcacaoDasEntrevistas resultado = await cenario.MarcarAsync();
        resultado.Quantidade.Should().Be(2);
        cenario.Indicacao.Encaminhamentos.Gravados.Select(static e => e.ConvocacaoId).Should().Equal(cenario.Pessoas.Take(2).Select(static p => p.Id));
        cenario.Sessoes.Should().HaveCount(2);
    }

    [Fact]
    public async Task AgendarEspera_BancaCadastradaNoEmpate_UsaDeclaradaDepoisCadastrada()
    {
        CenarioDaMarcacaoDasEntrevistas cenario = new();
        await cenario.PrepararAsync(2, cadastrarOutra: true);
        cenario.Periodos(TimeSpan.FromMinutes(30), CenarioDaMarcacaoDasEntrevistas.Inicio.AddHours(2));
        ResultadoDaMarcacaoDasEntrevistas resultado = await cenario.MarcarAsync();
        resultado.Quantidade.Should().Be(2);
        cenario.Sessoes.Select(static s => s.BancaId).Should().Equal(cenario.Analise.Bancas.Select(static b => b.Id));
        cenario.Sessoes.Select(static s => s.IniciaEm).Should().OnlyContain(i => i == CenarioDaMarcacaoDasEntrevistas.Inicio);
    }

    [Fact]
    public async Task AgendarEspera_SemDuracao_NaoIncluiNemDevolveMensagens()
    {
        CenarioDaMarcacaoDasEntrevistas cenario = new();
        await cenario.PrepararAsync(2);
        cenario.Periodos(null, CenarioDaMarcacaoDasEntrevistas.Inicio.AddHours(2));
        ResultadoDaMarcacaoDasEntrevistas resultado = await cenario.MarcarAsync();
        resultado.Quantidade.Should().Be(0);
        resultado.Mensagens.Should().BeEmpty();
        cenario.Indicacao.Encaminhamentos.Gravados.Should().BeEmpty();
        cenario.Sessoes.Should().BeEmpty();
    }

    [Fact]
    public async Task AgendarEspera_HorarioOcupado_EsperaTerminoDaSessao()
    {
        CenarioDaMarcacaoDasEntrevistas cenario = new();
        await cenario.PrepararAsync(1);
        cenario.Periodos(TimeSpan.FromMinutes(30), CenarioDaMarcacaoDasEntrevistas.Inicio.AddHours(2));
        cenario.Agenda.ListarHorariosOcupadosAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([new HorarioOcupadoDaBanca(cenario.Declarada.Id, CenarioDaMarcacaoDasEntrevistas.Inicio, CenarioDaMarcacaoDasEntrevistas.Inicio.AddMinutes(30))]);
        (await cenario.MarcarAsync()).Quantidade.Should().Be(1);
        cenario.Sessoes.Single().IniciaEm.Should().Be(CenarioDaMarcacaoDasEntrevistas.Inicio.AddMinutes(30));
    }
}

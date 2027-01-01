namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

public sealed class MarcacaoDasEntrevistasDaAnaliseTests
{
    [Fact]
    public async Task Handle_EntrevistaMarcada_RegistrosEMensagensNaoContemAModalidade()
    {
        CenarioDaMarcacaoDasEntrevistas cenario = await CenarioComEntrevistaAsync();
        IConvocacaoReader convocacoes = Substitute.For<IConvocacaoReader>();
        convocacoes.DaInscricaoAsync(cenario.Pessoas[0].InscricaoId, Arg.Any<CancellationToken>()).Returns([cenario.Pessoas[0]]);
        LoggerCapturadoDeTeste<EncaminharConvocacaoAsBancasHandler> log = new();
        EncaminharConvocacaoAsBancasHandler handler = new(cenario.Agenda, TimeProvider.System);
        IEnumerable<object> mensagens = await handler.Handle(new(cenario.Indicacao.ProcessoId, cenario.Pessoas[0].InscricaoId, cenario.Pessoas[0].Id),
            Substitute.For<IProcessoSeletivoRepository>(), convocacoes, cenario.Encaminhamento(FormaDeEncaminhamento.Automatica),
            Substitute.For<IUnitOfWork>(), log, CancellationToken.None);
        cenario.Sessoes.Should().ContainSingle();
        log.Registros.Should().NotBeEmpty();
        log.Registros.Should().OnlyContain(registro => registro.Excecao == null);
        mensagens.OfType<SessaoDoParticipanteDefinidaEvent>().Should().ContainSingle();
        string conteudo = JsonSerializer.Serialize(log.Registros) + JsonSerializer.Serialize(mensagens);
        conteudo.Should().NotContain(cenario.Pessoas[0].GrupoDeVagasDeOrigem.ModalidadeCodigo)
            .And.NotContain(cenario.Pessoas[0].GrupoDeVagasDeOrigem.ModalidadeNome);
    }

    private static async Task<CenarioDaMarcacaoDasEntrevistas> CenarioComEntrevistaAsync()
    {
        CenarioDaMarcacaoDasEntrevistas cenario = new();
        await cenario.PrepararAsync(1);
        cenario.Periodos(TimeSpan.FromMinutes(30), CenarioDaMarcacaoDasEntrevistas.Inicio.AddHours(1));
        return cenario;
    }

    [Fact]
    public async Task Encaminhar_EntrevistaAutomatica_MarcaEDevolveMensagens()
    {
        CenarioDaMarcacaoDasEntrevistas cenario = new();
        await cenario.PrepararAsync(1);
        cenario.Periodos(TimeSpan.FromMinutes(30), CenarioDaMarcacaoDasEntrevistas.Inicio.AddHours(1));
        ResultadoDoEncaminhamento resultado = await cenario.Encaminhamento(FormaDeEncaminhamento.Automatica)
            .EncaminharAsync(cenario.Pessoas[0], CancellationToken.None);
        resultado.Encaminhadas.Should().Be(1);
        resultado.Mensagens.OfType<SessaoDoParticipanteDefinidaEvent>().Should().ContainSingle();
        resultado.Mensagens.OfType<AtualizarSalasDaSessao>().Should().ContainSingle();
        cenario.Sessoes.Should().ContainSingle();
    }

    [Fact]
    public async Task Encaminhar_EntrevistaManual_NaoMarca()
    {
        CenarioDaMarcacaoDasEntrevistas cenario = new();
        await cenario.PrepararAsync(1);
        ResultadoDoEncaminhamento resultado = await cenario.Encaminhamento(FormaDeEncaminhamento.Manual)
            .EncaminharAsync(cenario.Pessoas[0], CancellationToken.None);
        resultado.Mensagens.Should().BeEmpty();
        cenario.Sessoes.Should().BeEmpty();
        cenario.Indicacao.Encaminhamentos.Gravados.Should().BeEmpty();
    }

    [Fact]
    public async Task Encaminhar_EntrevistaEOutraAnalise_EncaminhaAmbas()
    {
        CenarioDaMarcacaoDasEntrevistas cenario = new();
        await cenario.PrepararAsync(1, incluirOutraAnalise: true);
        cenario.Periodos(TimeSpan.FromMinutes(30), CenarioDaMarcacaoDasEntrevistas.Inicio.AddHours(1));
        ResultadoDoEncaminhamento resultado = await cenario.Encaminhamento(FormaDeEncaminhamento.Automatica)
            .EncaminharAsync(cenario.Pessoas[0], CancellationToken.None);
        resultado.Encaminhadas.Should().Be(2);
        cenario.Indicacao.Encaminhamentos.Gravados.Should().HaveCount(2);
        cenario.Sessoes.Should().ContainSingle();
        resultado.Mensagens.OfType<SessaoDoParticipanteDefinidaEvent>().Should().ContainSingle();
    }

    [Fact]
    public async Task EhEntrevista_BancasPorVideoEPresencial_NaoMarcaAutomaticamente()
    {
        CenarioDaMarcacaoDasEntrevistas cenario = new();
        await cenario.PrepararAsync(1, cadastrarOutra: true);
        SessaoDaBanca presencial = SessaoDaBanca.Criar("PRESENCIAL", "Sala", null, "banca").Value
            ?? throw new InvalidOperationException("A sessão deve ser válida.");
        AnaliseDevida mista = cenario.Analise with { Bancas = [cenario.Analise.Bancas[0], cenario.Analise.Bancas[1] with { Sessao = presencial }] };
        EncaminhamentoDaConvocacaoAsBancas.EhEntrevista(cenario.Analise).Should().BeTrue();
        EncaminhamentoDaConvocacaoAsBancas.EhEntrevista(mista).Should().BeFalse();
    }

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

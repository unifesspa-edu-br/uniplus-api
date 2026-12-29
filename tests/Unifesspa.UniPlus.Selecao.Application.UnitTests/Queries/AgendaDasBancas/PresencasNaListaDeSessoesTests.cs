namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class PresencasNaListaDeSessoesTests
{
    private const PermissaoSelecao Registrar = PermissaoSelecao.SessoesDaBancaRegistrarPresenca;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact(DisplayName = "Quem conduz a banca recebe a presença, o motivo do edital e se pode registrar")]
    public async Task Handle_QuemRegistra_RecebeAPresenca()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar, outras: Registrar);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true), ("2027000002", true), ("2027000003", true));
        cenario.Mostrar(item);
        cenario.Agenda.PassarOTempoAte(CenarioDaAgendaDeTeste.Inicio);
        cenario.MostrarPresencas(Falta(cenario, item, 0) with { Corrigida = true },
            new(item.Participacoes[1].ParticipacaoId, SituacaoDaPresenca.Presente, null, CenarioDaAgendaDeTeste.Inicio, false));

        SessaoAgendadaDto sessao = (await cenario.ListarAsync()).Itens.Single();

        ConferirFaltaCorrigida(sessao.Participantes[0].Presenca!, cenario.Presencas.MotivoDaFalta);
        (sessao.Participantes[1].Presenca!.Situacao.Codigo, sessao.Participantes[1].Presenca!.Motivo).Should().Be(("PRESENTE", null));
        sessao.Participantes[2].Presenca.Should().BeNull();
        (sessao.RegistrarPresenca, sessao.RegistrarFalta).Should().Be((new AcaoDaSessaoDto(true, null), new AcaoDaSessaoDto(true, null)));
    }

    [Fact(DisplayName = "Dentro da tolerância que valia quando a sessão foi marcada, só a presença é permitida")]
    public async Task Handle_DentroDaTolerancia_PermiteSoAPresenca()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar, outras: Registrar);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true));
        cenario.Mostrar(item);
        cenario.Presencas.InformarTolerancia(15, item.Sessao.AgendadaEm.AddDays(-1));
        cenario.Agenda.PassarOTempoAte(CenarioDaAgendaDeTeste.Inicio.AddMinutes(14));

        SessaoAgendadaDto sessao = (await cenario.ListarAsync()).Itens.Single();

        (sessao.RegistrarPresenca, sessao.RegistrarFalta).Should().Be(
            (new AcaoDaSessaoDto(true, null), new AcaoDaSessaoDto(false, SessaoDaBancaErrors.FaltaAntesDaTolerancia().Message)));
    }

    [Theory(DisplayName = "Na sessão que ficou antes do primeiro dia permitido, só se permite registrar onde já há o que corrigir")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_EnvioProrrogado_PermiteSoACorrecao(bool haRegistro)
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar, outras: Registrar);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true), ("2027000002", true));
        cenario.Mostrar(item);
        cenario.MostrarPresencas(haRegistro ? [Falta(cenario, item, 0)] : []);
        cenario.Agenda.TerminarOEnvioEm(CenarioDaAgendaDeTeste.Inicio);
        cenario.Agenda.PassarOTempoAte(CenarioDaAgendaDeTeste.Inicio);

        SessaoAgendadaDto sessao = (await cenario.ListarAsync()).Itens.Single();

        (sessao.RegistrarPresenca!.Permitida, sessao.RegistrarFalta!.Permitida).Should().Be((haRegistro, haRegistro));
    }

    [Theory(DisplayName = "A unidade e quem só integra a banca não recebem a presença, que nem é consultada")]
    [InlineData(PermissaoSelecao.SessoesDaBancaAgendar)]
    [InlineData(PermissaoSelecao.SessoesDaBancaConsultar)]
    public async Task Handle_QuemNaoRegistra_NaoRecebeNemConsultaAPresenca(PermissaoSelecao permissao)
    {
        CenarioDasConsultasDaAgenda cenario = new(permissao);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true));
        cenario.Mostrar(item);
        cenario.MostrarPresencas(Falta(cenario, item, 0));

        string json = JsonSerializer.Serialize((await cenario.ListarAsync()).Itens.Single(), Json);

        json.Should().NotContain("presenca").And.NotContain("registrarPresenca").And.NotContainEquivalentOf("falta").And.NotContain("MOTIVO_A");
        await cenario.Reader.DidNotReceiveWithAnyArgs().ListarPresencasAsync(default!, default);
        await cenario.Presencas.Motivos.DidNotReceiveWithAnyArgs().ListarDaVersaoPublicadaAsync(default, default, default);
    }

    [Fact]
    public async Task Handle_AntesDoInicioOuComResultado_DizPorQueNaoSeRegistra()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar, outras: Registrar);
        cenario.Mostrar(cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true)));
        (await cenario.ListarAsync()).Itens.Single().RegistrarPresenca
            .Should().Be(new AcaoDaSessaoDto(false, SessaoDaBancaErrors.AindaNaoComecou().Message));

        cenario.Agenda.PassarOTempoAte(CenarioDaAgendaDeTeste.Inicio);
        cenario.Presencas.PublicarResultado();
        (await cenario.ListarAsync()).Itens.Single().RegistrarPresenca
            .Should().Be(new AcaoDaSessaoDto(false, SessaoDaBancaErrors.ResultadoPublicado().Message));
    }

    [Fact(DisplayName = "Com presença registrada, quem agenda sabe que o pedido precisa do motivo, sem receber a presença")]
    public async Task Handle_QuemAgenda_RecebeSeORegistroExigeOMotivo()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true));
        cenario.Mostrar(item);
        cenario.MostrarPresencas(new PresencaNaAgenda(
            item.Participacoes[0].ParticipacaoId, SituacaoDaPresenca.Presente, null, CenarioDaAgendaDeTeste.Inicio, false));
        cenario.Agenda.PassarOTempoAte(CenarioDaAgendaDeTeste.Termino.AddMinutes(1));

        SessaoAgendadaDto sessao = (await cenario.ListarAsync()).Itens.Single();

        sessao.Participantes.Single().Remarcar.Should().Be(new AcaoDeRemarcarDto(true, null, true));
        sessao.Acoes!.AlterarDados.Should().Be(new AcaoDaSessaoDto(true, null));
        sessao.Acoes.AlterarHorario.Should().Be(new AcaoDeRemarcarDto(true, null, true));
        JsonSerializer.Serialize(sessao, Json).Should().Contain("\"exigeMotivoDaRemarcacao\":true").And.NotContain("presenca");
    }

    [Fact(DisplayName = "Quem agenda recebe, por pessoa, se ela pode ser remarcada, sem saber o que a banca registrou")]
    public async Task Handle_QuemAgenda_RecebeQuemPodeSerRemarcado()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true), ("2027000002", true));
        cenario.Mostrar(item);
        cenario.MostrarPresencas(Falta(cenario, item, 0));
        cenario.Agenda.PassarOTempoAte(CenarioDaAgendaDeTeste.Termino.AddMinutes(1));

        SessaoAgendadaDto sessao = (await cenario.ListarAsync()).Itens.Single();

        sessao.Participantes.Select(participante => participante.Remarcar).Should().Equal(
            new AcaoDeRemarcarDto(false, SessaoDaBancaErrors.RemarcacaoDaPessoaImpedida().Message, false), new AcaoDeRemarcarDto(true, null, false));
        sessao.Acoes!.AlterarDados.Should().Be(new AcaoDaSessaoDto(true, null));
        sessao.Acoes.AlterarHorario.Should().Be(new AcaoDeRemarcarDto(false, SessaoDaBancaErrors.RemarcacaoDaSessaoImpedida().Message, false));
        sessao.Acoes.PassarParticipantes.Permitida.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_QuemSoConsulta_NaoRecebeSePodeRemarcar()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar, outras: Registrar);
        cenario.Mostrar(cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true)));

        JsonSerializer.Serialize((await cenario.ListarAsync()).Itens.Single(), Json).Should().NotContain("remarcar\"").And.NotContain("acoes");
        await cenario.Reader.DidNotReceiveWithAnyArgs().ListarRegistrosDaBancaAsync(default!, default);
    }

    [Fact(DisplayName = "Na banca encerrada a presença continua visível, sem o que se pode fazer com ela")]
    public async Task Handle_BancaEncerrada_TrazSoAPresenca()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConduzir, outras: Registrar);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true));
        cenario.Mostrar(item);
        cenario.MostrarPresencas(Falta(cenario, item, 0));
        cenario.Agenda.EncerrarABanca();

        SessaoAgendadaDto sessao = (await cenario.ListarAsync()).Itens.Single();

        (sessao.RegistrarPresenca, sessao.RegistrarFalta, sessao.Acoes, sessao.Participantes[0].Remarcar).Should().Be((null, null, null, null));
        sessao.Participantes[0].Presenca.Should().NotBeNull();
    }

    [Theory(DisplayName = "Todos recebem a tolerância que valia quando a sessão foi marcada, ausente se a unidade não a tinha informado")]
    [InlineData(PermissaoSelecao.SessoesDaBancaAgendar)]
    [InlineData(PermissaoSelecao.SessoesDaBancaConsultar)]
    public async Task Handle_Tolerancia_EAQueValiaQuandoFoiMarcada(PermissaoSelecao permissao)
    {
        CenarioDasConsultasDaAgenda cenario = new(permissao);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true));
        cenario.Mostrar(item);
        JsonSerializer.Serialize((await cenario.ListarAsync()).Itens.Single(), Json).Should().NotContain("toleranciaDeAtrasoDaPessoaCandidataEmMinutos");

        cenario.Presencas.InformarTolerancia(15, item.Sessao.AgendadaEm.AddDays(-1));
        cenario.Presencas.InformarTolerancia(30, item.Sessao.AgendadaEm.AddDays(1));

        (await cenario.ListarAsync()).Itens.Single().ToleranciaDeAtrasoDaPessoaCandidataEmMinutos.Should().Be(15);
    }

    [Fact]
    public void ToString_RegistrosComAPresenca_NaoAImprimem()
    {
        PresencaNaAgenda presenca = new(Guid.Empty, SituacaoDaPresenca.Falta, Guid.Empty, default, true);
        MotivoDaPresencaDto motivo = new(Guid.Empty, "Descrição");
        PresencaNaSessaoDto dto = new(CodigoComRotulo<SituacaoDaPresenca>.De(SituacaoDaPresenca.Falta), motivo, default, true);

        $"{presenca}{motivo}{dto}".Should().Be($"{nameof(PresencaNaAgenda)}{nameof(MotivoDaPresencaDto)}{nameof(PresencaNaSessaoDto)}");
    }

    [Fact(DisplayName = "A falha de um motivo fora da versão do edital não diz a situação nem o motivo da pessoa")]
    public async Task Handle_MotivoForaDaVersao_FalhaSemDizerODaPessoa()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar, outras: Registrar);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true));
        Guid motivoId = Guid.CreateVersion7();
        cenario.Mostrar(item);
        cenario.MostrarPresencas(Falta(cenario, item, 0) with { MotivoId = motivoId });

        string mensagem = (await cenario.Invoking(static alvo => alvo.ListarAsync()).Should().ThrowAsync<InvalidOperationException>()).Which.Message;

        mensagem.Should().Contain("versão do edital").And.NotContain(motivoId.ToString()).And.NotContainEquivalentOf("falta").And.NotContainEquivalentOf("motivo");
    }

    private static void ConferirFaltaCorrigida(PresencaNaSessaoDto falta, Guid motivoId)
    {
        (falta.Situacao.Codigo, falta.Situacao.Rotulo, falta.RegistradaEm, falta.Corrigida)
            .Should().Be(("FALTA", "Falta", CenarioDaAgendaDeTeste.Inicio, true));
        falta.Motivo.Should().Be(new MotivoDaPresencaDto(motivoId, "Descrição de MOTIVO_A"));
    }

    private static PresencaNaAgenda Falta(CenarioDasConsultasDaAgenda cenario, SessaoNaAgenda item, int pessoa) =>
        new(item.Participacoes[pessoa].ParticipacaoId, SituacaoDaPresenca.Falta, cenario.Presencas.MotivoDaFalta, CenarioDaAgendaDeTeste.Inicio, false);
}

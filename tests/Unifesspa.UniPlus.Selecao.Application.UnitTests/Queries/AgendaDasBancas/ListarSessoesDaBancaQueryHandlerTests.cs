namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NSubstitute.Extensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ListarSessoesDaBancaQueryHandlerTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static TheoryData<PermissaoSelecao> PermissoesDeQuemAgenda => [PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar];

    public static TheoryData<PermissaoSelecao> PermissoesDaBanca => [PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaConsultar];

    [Theory]
    [MemberData(nameof(PermissoesDeQuemAgenda))]
    public async Task Handle_QuemAgenda_RecebeOQuePodeFazerEmCadaSessao(PermissaoSelecao permissao)
    {
        CenarioDasConsultasDaAgenda cenario = new(permissao);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true));
        cenario.Mostrar(item);

        SessaoAgendadaDto sessao = (await cenario.ListarAsync()).Itens.Single();

        sessao.Acoes.Should().Be(new AcoesDaSessaoDto(new(true, null), new(true, null, false), new(true, null), new(true, null)));
        (sessao.Id, sessao.VersaoDaSessao, sessao.PrecisaRemarcar).Should().Be((item.Sessao.Id, item.Sessao.VersaoDaSessao, false));
    }

    [Fact(DisplayName = "As ações são as que a própria sessão calcula, com as pessoas que já passaram por ela")]
    public async Task Handle_SessaoEmAndamento_RepeteOMotivoDaPropriaSessao()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true), ("2027000002", false));
        cenario.Mostrar(item);
        DateTimeOffset durante = CenarioDaAgendaDeTeste.Inicio.AddMinutes(30);
        cenario.Agenda.PassarOTempoAte(durante);
        PrimeiroDiaPermitido primeiroDia = await cenario.Agenda.Chamadas().PrimeiroDiaAsync(item.Sessao, CancellationToken.None);
        AcoesDaSessao esperadas = item.Sessao.Acoes(item.ConvocacoesQueJaParticiparam, primeiroDia, SituacaoParaRemarcar.Livre, durante);

        AcoesDaSessaoDto acoes = (await cenario.ListarAsync()).Itens.Single().Acoes!;

        ConferirAcoesDaSessaoEmAndamento(acoes, esperadas);
    }

    private static void ConferirAcoesDaSessaoEmAndamento(AcoesDaSessaoDto acoes, AcoesDaSessao esperadas)
    {
        acoes.AlterarDados.Should().Be(new AcaoDaSessaoDto(false, esperadas.AlterarDados.Motivo));
        acoes.AlterarHorario.Should().Be(new AcaoDeRemarcarDto(false, esperadas.AlterarHorario.Motivo, false));
        acoes.IncluirParticipantes.Should().Be(new AcaoDaSessaoDto(false, esperadas.IncluirParticipantes.Motivo));
        acoes.PassarParticipantes.Should().Be(new AcaoDaSessaoDto(false, esperadas.PassarParticipantes.Motivo));
        acoes.AlterarDados.Motivo.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Handle_QuemSoConsulta_NaoRecebeAcoes()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        cenario.Mostrar(cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true)));

        string json = JsonSerializer.Serialize((await cenario.ListarAsync()).Itens.Single(), Json);

        json.Should().NotContain("acoes");
    }

    [Fact(DisplayName = "Na banca encerrada as sessões continuam na lista, sem as ações, mesmo para quem agenda")]
    public async Task Handle_BancaEncerrada_NaoTrazAcoes()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);
        cenario.Mostrar(cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true)));
        cenario.Agenda.EncerrarABanca();

        (await cenario.ListarAsync()).Itens.Should().ContainSingle().Which.Acoes.Should().BeNull();
    }

    [Fact(DisplayName = "Saem só os participantes vigentes, pelo número da inscrição, e a sessão que ficou sem ninguém continua na lista")]
    public async Task Handle_Participantes_TrazSoOsVigentesEmOrdem()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        SessaoNaAgenda comPessoas = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000003", true), ("2027000001", true), ("2027000002", false));
        cenario.Mostrar(comPessoas, cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000003", false)));

        IReadOnlyList<SessaoAgendadaDto> sessoes = (await cenario.ListarAsync()).Itens;

        sessoes[0].Participantes.Select(participante => participante.NumeroInscricao).Should().Equal("2027000001", "2027000003");
        sessoes[0].Participantes[0].ConvocacaoId.Should().Be(comPessoas.Participacoes[1].ConvocacaoId);
        sessoes[1].Participantes.Should().BeEmpty();
        await cenario.ConferirRegistroAsync(ResourceTiposSelecao.Inscricao, true, comPessoas.Participacoes[0].InscricaoId, comPessoas.Participacoes[1].InscricaoId);
    }

    [Theory(DisplayName = "Quem lê como banca recebe o nome de exibição de quem participa, lido uma vez por página e só depois do registro")]
    [MemberData(nameof(PermissoesDaBanca))]
    public async Task Handle_ComoBanca_TrazONomeDepoisDoRegistro(PermissaoSelecao permissao)
    {
        CenarioDasConsultasDaAgenda cenario = new(permissao);
        SessaoNaAgenda primeira = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true), ("2027000002", false));
        SessaoNaAgenda segunda = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000003", true));
        cenario.Mostrar(primeira, segunda);
        Guid[] vigentes = [primeira.Participacoes[0].InscricaoId, segunda.Participacoes[0].InscricaoId];

        IReadOnlyList<SessaoAgendadaDto> sessoes = (await cenario.ListarAsync()).Itens;

        sessoes.Select(sessao => sessao.Participantes.Single().Nome).Should().Equal(vigentes.Select(CenarioDasConsultasDaAgenda.NomeDe));
        await cenario.Identificacao.ReceivedWithAnyArgs(1).LerNomesAsync(default, default!, default);
        ConferirRegistroAntesDaLeitura(cenario, vigentes);
    }

    [Fact(DisplayName = "Quem agenda pela unidade e está designado à banca recebe o nome e as ações, com o acesso registrado pela banca")]
    public async Task Handle_DaUnidadeEDaBanca_TrazONomeEAsAcoes()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar, outras: PermissaoSelecao.SessoesDaBancaConsultar);
        SessaoNaAgenda item = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true));
        cenario.Mostrar(item);
        cenario.LerPor(PermissaoSelecao.SessoesDaBancaConsultar);
        Guid inscricaoId = item.Participacoes[0].InscricaoId;

        SessaoAgendadaDto sessao = (await cenario.ListarAsync()).Itens.Single();

        sessao.Participantes.Single().Nome.Should().Be(CenarioDasConsultasDaAgenda.NomeDe(inscricaoId));
        sessao.Acoes.Should().NotBeNull();
        await cenario.ConferirRegistroPorAsync(PermissaoSelecao.SessoesDaBancaConsultar.Codigo, ResourceTiposSelecao.Inscricao, true, inscricaoId);
    }

    [Fact]
    public async Task Handle_InscricaoSemNome_OmiteOCampo()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        cenario.Mostrar(cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true)));
        cenario.Identificacao.Configure().LerNomesAsync(default, default!, default).ReturnsForAnyArgs(new Dictionary<Guid, string>());

        JsonSerializer.Serialize((await cenario.ListarAsync()).Itens.Single(), Json).Should().NotContain("\"nome\"");
    }

    [Fact(DisplayName = "A sessão por videoconferência diz só se os links foram informados, e não tem local")]
    public async Task Handle_VideoconferenciaSemLinks_DizQueNaoForamInformados()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar, "VIDEOCONFERENCIA");
        cenario.Mostrar(cenario.Sessao(CenarioDaAgendaDeTeste.Videoconferencia, ("2027000001", true)));

        SessaoAgendadaDto sessao = (await cenario.ListarAsync()).Itens.Single();

        (sessao.LinkDaEntrevistaInformado, sessao.LinkDaDiscussaoInformado, sessao.Local).Should().Be((false, false, null));
        JsonSerializer.Serialize(sessao, Json).Should().NotContain("\"local\"");
    }

    [Fact]
    public async Task Handle_Presencial_OmiteOsCamposDaVideoconferencia()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);
        cenario.Mostrar(cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true)));

        SessaoAgendadaDto sessao = (await cenario.ListarAsync()).Itens.Single();

        sessao.Local.Should().Be(CenarioDaAgendaDeTeste.Local);
        JsonSerializer.Serialize(sessao, Json).Should().NotContain("link").And.NotContain("Link").And.NotContain("motivo");
    }

    [Fact(DisplayName = "Com o envio prorrogado para depois da sessão, ela precisa ser remarcada")]
    public async Task Handle_EnvioProrrogado_PedeParaRemarcar()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        cenario.Mostrar(cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true)));
        cenario.Agenda.TerminarOEnvioEm(InstanteEmBelem.Em(2027, 2, 10, 23, 59));

        (await cenario.ListarAsync()).Itens.Single().PrecisaRemarcar.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_VariasSessoesDaMesmaChamada_LeOPrazoDaChamadaUmaVez()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);
        cenario.Mostrar([.. Enumerable.Range(1, 5).Select(n => cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ($"202700000{n}", true)))]);

        (await cenario.ListarAsync(cenario.Agenda.Banca.ChamadaId)).Itens.Should().HaveCount(5);

        await cenario.Agenda.ChamadasPublicadas.ReceivedWithAnyArgs(1).DoProcessoAsync(default, default);
        await cenario.Reader.Received(1).ListarSessoesAsync(
            new PedidoDaAgenda(cenario.Agenda.Banca.BancaId, cenario.Agenda.Banca.ChamadaId, CenarioDasConsultasDaAgenda.PrimeiraPagina), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SemPessoaAExibir_NaoRegistraAcessoNemLeNomes()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        cenario.Mostrar(cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", false)));

        await cenario.ListarAsync();

        await cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await cenario.Identificacao.DidNotReceiveWithAnyArgs().LerNomesAsync(default, default!, default);
    }

    [Fact]
    public async Task Handle_LeituraDosNumeros_RegistraAntesDeLer()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        SessaoNaAgenda sessao = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true), ("2027000002", false));
        cenario.Mostrar(sessao);
        Guid inscricaoId = sessao.Participacoes[0].InscricaoId;

        await cenario.ListarAsync();

        Received.InOrder(() =>
        {
            _ = cenario.Verificador.RegistrarParaCadaAsync(cenario.Acesso.Decisao, ResourceTiposSelecao.Inscricao,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { inscricaoId })), true, Arg.Any<CancellationToken>());
            _ = cenario.Reader.LerNumerosAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { inscricaoId })), Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_LeituraDosNumerosFalha_JaRegistrouOAcesso()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        SessaoNaAgenda sessao = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true));
        cenario.Mostrar(sessao);
        cenario.Reader.Configure().LerNumerosAsync(default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException());

        await cenario.Invoking(static alvo => alvo.ListarAsync()).Should().ThrowAsync<InvalidOperationException>();

        await cenario.ConferirRegistroAsync(ResourceTiposSelecao.Inscricao, true, sessao.Participacoes[0].InscricaoId);
    }

    [Fact]
    public async Task Handle_LeituraDosNumerosVazia_JaRegistrouOAcesso()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        SessaoNaAgenda sessao = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true));
        cenario.Mostrar(sessao);
        cenario.Reader.Configure().LerNumerosAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, string>());

        await cenario.Invoking(static alvo => alvo.ListarAsync()).Should().ThrowAsync<KeyNotFoundException>();

        await cenario.ConferirRegistroAsync(ResourceTiposSelecao.Inscricao, true, sessao.Participacoes[0].InscricaoId);
    }

    [Fact]
    public async Task Handle_RegistroDeAcessoFalho_NaoEntregaALista()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConsultar);
        cenario.Mostrar(cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("2027000001", true)));
        cenario.FalharNoRegistro();

        await cenario.Invoking(static alvo => alvo.ListarAsync()).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        await cenario.Identificacao.DidNotReceiveWithAnyArgs().LerNomesAsync(default, default!, default);
        await cenario.Reader.DidNotReceiveWithAnyArgs().LerNumerosAsync(default!, default);
    }

    [Fact(DisplayName = "O número da inscrição e o nome não saem na impressão dos registros que os carregam")]
    public void ToString_RegistrosComONumeroEONome_NaoOsImprimem()
    {
        string impresso = $"{new ParticipanteDaSessaoDto(Guid.Empty, Guid.Empty, "2027000001", "Pessoa de Exemplo")}{new ConvocacaoSemSessaoDto(Guid.Empty, Guid.Empty, "2027000001", "Pessoa de Exemplo")}";

        impresso.Should().NotContain("2027000001").And.NotContain("Pessoa de Exemplo");
    }

    private static void ConferirRegistroAntesDaLeitura(CenarioDasConsultasDaAgenda cenario, Guid[] inscricoes) => Received.InOrder(() =>
    {
        _ = cenario.Verificador.RegistrarParaCadaAsync(cenario.Acesso.Decisao, ResourceTiposSelecao.Inscricao,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(inscricoes)), true, Arg.Any<CancellationToken>());
        _ = cenario.Identificacao.LerNomesAsync(cenario.Agenda.Banca.ProcessoSeletivoId,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(inscricoes)), Arg.Any<CancellationToken>());
    });
}

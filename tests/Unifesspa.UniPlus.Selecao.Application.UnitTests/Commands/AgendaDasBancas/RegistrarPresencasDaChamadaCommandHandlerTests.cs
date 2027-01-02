namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDasPresencas;

public sealed class RegistrarPresencasDaChamadaCommandHandlerTests
{
    private readonly CenarioDasPresencas _cenario = new();
    private readonly SessaoAgendada _primeira;
    private readonly SessaoAgendada _segunda;
    private readonly Guid _pessoaDaPrimeira;
    private readonly Guid _pessoaDaSegunda;

    public RegistrarPresencasDaChamadaCommandHandlerTests()
    {
        (_primeira, ParticipantePedido primeira) = _cenario.Agenda.NovaSessao();
        (_segunda, ParticipantePedido segunda) = _cenario.Agenda.NovaSessao();
        _pessoaDaPrimeira = primeira.ParticipacaoAnteriorId!.Value;
        _pessoaDaSegunda = segunda.ParticipacaoAnteriorId!.Value;
    }

    [Fact]
    public async Task Handle_MaisDeCemSessoesVazias_RecusaAntesDosBloqueios()
    {
        RegistrarPresencasDaChamadaCommand pedido = Pedido() with
        { Sessoes = [.. Enumerable.Range(0, 101).Select(_ => new PresencasDaSessaoInformadas(Guid.NewGuid(), 1, []))] };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().ContainSingle().Which.Should().Be(("sessoes", CodigosDeValidacao.Tamanho));
        await _cenario.Agenda.Processos.DidNotReceiveWithAnyArgs().TravarParaLeituraAsync(default, default);
        await _cenario.Agenda.Composicoes.DidNotReceiveWithAnyArgs().TravarParaDecidirAsync(default, default, default);
        await _cenario.Agenda.Agenda.DidNotReceiveWithAnyArgs().TravarSessoesAsync(default!, default, default);
        await _cenario.Agenda.Avaliacoes.DidNotReceiveWithAnyArgs().TravarAsync((IReadOnlyCollection<Guid>)default!, default, default);
    }

    [Fact]
    public async Task Handle_CemSessoesComUmRegistro_AceitaQuantidade()
    {
        RegistrarPresencasDaChamadaCommand pedido = Pedido() with
        {
            Sessoes = [.. Enumerable.Range(0, 100)
            .Select(_ => new PresencasDaSessaoInformadas(Guid.NewGuid(), 1, [Presente(Guid.NewGuid())]))]
        };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Should().NotContain(e => e.Error.Code == CodigosDeValidacao.Tamanho);
        await _cenario.Agenda.Agenda.Received(1).TravarSessoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 100),
            Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SessaoSemRegistrosEntreValidas_RecusaNoCampoDaSessao()
    {
        RegistrarPresencasDaChamadaCommand pedido = Pedido();
        (SessaoAgendada terceira, ParticipantePedido pessoa) = _cenario.Agenda.NovaSessao();
        pedido = pedido with
        {
            Sessoes = [pedido.Sessoes![0], pedido.Sessoes[1] with { Registros = [] },
            new(terceira.Id, terceira.VersaoDaSessao, [Presente(pessoa.ParticipacaoAnteriorId!.Value)])]
        };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code, e.Error.Message)).Should().Contain(
            ("sessoes[1].registros", CodigosDeValidacao.Obrigatorio, "Informe a presença ou a falta de ao menos uma pessoa."));
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_FormatoInvalidoEmDuasSessoes_DevolveAsDuasRecusas()
    {
        RegistrarPresencasDaChamadaCommand pedido = Pedido();
        pedido = pedido with { Sessoes = [.. pedido.Sessoes!.Select(s => s with { Registros = [s.Registros![0] with { Situacao = "inválida" }] })] };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("sessoes[0].registros[0].situacao", CodigosDeValidacao.Formato), ("sessoes[1].registros[0].situacao", CodigosDeValidacao.Formato));
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_VersaoEFormatoInvalidos_ReuneAsRecusas()
    {
        RegistrarPresencasDaChamadaCommand pedido = Pedido();
        pedido = pedido with
        {
            Sessoes = [pedido.Sessoes![0] with { VersaoDaSessao = 9 },
            pedido.Sessoes[1] with { Registros = [new(_pessoaDaSegunda, "inválida", null)] }]
        };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("sessoes[1].registros[0].situacao", CodigosDeValidacao.Formato),
            ("sessoes[0].versaoDaSessao", SessaoDaBancaErrorCodes.AlteradaPorOutraPessoa));
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_IdentificadorEVersaoAusentes_ConfereOutraSessao()
    {
        RegistrarPresencasDaChamadaCommand pedido = Pedido();
        pedido = pedido with { Sessoes = [pedido.Sessoes![0] with { SessaoId = null, VersaoDaSessao = null }, pedido.Sessoes[1]] };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("sessoes[0].sessaoId", CodigosDeValidacao.Obrigatorio), ("sessoes[0].versaoDaSessao", CodigosDeValidacao.Obrigatorio));
        await _cenario.Agenda.Agenda.Received(1).ObterNaBancaAsync(_segunda.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _cenario.Agenda.Agenda.Received(1).TravarSessoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(_segunda.Id)),
            Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_FormatoVersaoEAnalise_OrdenaAsRecusas()
    {
        _cenario.Agenda.Presencas.ComVoto.Add(_pessoaDaPrimeira);
        RegistrarPresencasDaChamadaCommand pedido = Pedido();
        pedido = pedido with
        {
            Sessoes = [pedido.Sessoes![0] with { VersaoDaSessao = 9, Registros = [_cenario.Falta(_pessoaDaPrimeira)] },
            pedido.Sessoes[1] with { Registros = [new(_pessoaDaSegunda, "inválida", null)] }]
        };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("sessoes[1].registros[0].situacao", CodigosDeValidacao.Formato),
            ("sessoes[0].versaoDaSessao", SessaoDaBancaErrorCodes.AlteradaPorOutraPessoa),
            ("sessoes[0].registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto));
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_VersaoAusenteEmSessaoExistente_RecusaSemCompararVersao()
    {
        RegistrarPresencasDaChamadaCommand pedido = Pedido();
        pedido = pedido with { Sessoes = [pedido.Sessoes![0] with { VersaoDaSessao = null }, pedido.Sessoes[1]] };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(("sessoes[0].versaoDaSessao", CodigosDeValidacao.Obrigatorio));
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_IdentificadoresAusentes_NaoRecusaRepeticaoEConfereOutraSessao()
    {
        RegistrarPresencasDaChamadaCommand pedido = Pedido();
        pedido = pedido with
        {
            Sessoes = [pedido.Sessoes![0] with { SessaoId = null }, pedido.Sessoes[0] with { SessaoId = Guid.Empty },
            pedido.Sessoes[1] with { Registros = [new(_pessoaDaSegunda, "inválida", null)] }]
        };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("sessoes[0].sessaoId", CodigosDeValidacao.Obrigatorio), ("sessoes[1].sessaoId", CodigosDeValidacao.Obrigatorio),
            ("sessoes[2].registros[0].situacao", CodigosDeValidacao.Formato));
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_SessaoSemIdentificador_MantemPosicaoDaRecusaDaOutra()
    {
        _cenario.Agenda.Presencas.ComVoto.Add(_pessoaDaSegunda);
        RegistrarPresencasDaChamadaCommand pedido = Pedido();
        pedido = pedido with
        {
            Sessoes = [pedido.Sessoes![0] with { SessaoId = null },
            pedido.Sessoes[1] with { Registros = [_cenario.Falta(_pessoaDaSegunda)] }]
        };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("sessoes[0].sessaoId", CodigosDeValidacao.Obrigatorio),
            ("sessoes[1].registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto));
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_SessaoSemIdentificadorEJustificativa_NaoDizQueAJustificativaSobra()
    {
        RegistrarPresencasDaChamadaCommand pedido = Pedido() with { JustificativaDaCorrecao = "Corrige a presença da sessão." };
        pedido = pedido with { Sessoes = [pedido.Sessoes![0] with { SessaoId = null }, pedido.Sessoes[1]] };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(("sessoes[0].sessaoId", CodigosDeValidacao.Obrigatorio));
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_DuasSessoesValidas_GravaTodasComUmSalvamento()
    {
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(Pedido());

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().Equal(new SessaoDaBancaGravadaDto(_primeira.Id, 2), new SessaoDaBancaGravadaDto(_segunda.Id, 2));
        _cenario.Agenda.Presencas.Registros.Select(p => p.ParticipacaoId).Should().Equal(_pessoaDaPrimeira, _pessoaDaSegunda);
        await _cenario.Agenda.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await _cenario.Agenda.Agenda.Received(1).ListarAvaliacoesDaSessaoAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_primeira.Id) && ids.Contains(_segunda.Id) && ids.Count == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UmaPresencaRecusada_NaoGravaNenhuma()
    {
        _cenario.Agenda.Presencas.ComVoto.Add(_pessoaDaSegunda);
        RegistrarPresencasDaChamadaCommand pedido = Pedido();
        pedido = pedido with { Sessoes = [pedido.Sessoes![0], pedido.Sessoes[1] with { Registros = [_cenario.Falta(_pessoaDaSegunda)] }] };

        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Contain(("sessoes[1].registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto));
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_SessaoDeOutraChamada_RecusaSemGravar()
    {
        SessaoAgendada sessao = SessaoDeOutraChamada();
        sessao.ProcessoSeletivoId.Should().Be(_primeira.ProcessoSeletivoId);
        sessao.BancaId.Should().Be(_primeira.BancaId);
        sessao.ChamadaId.Should().NotBe(_primeira.ChamadaId);
        _cenario.Agenda.Agenda.ObterNaBancaAsync(sessao.Id, _cenario.Agenda.Banca.BancaId, Arg.Any<CancellationToken>()).Returns(sessao);
        RegistrarPresencasDaChamadaCommand pedido = Pedido();
        pedido = pedido with { Sessoes = [pedido.Sessoes![0], pedido.Sessoes[1] with { SessaoId = sessao.Id }] };

        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Error!.Code.Should().Be(SessaoDaBancaErrorCodes.NaoEncontrada);
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_VersaoDesatualizada_RecusaSemGravar()
    {
        RegistrarPresencasDaChamadaCommand pedido = Pedido();
        pedido = pedido with { Sessoes = [pedido.Sessoes![0], pedido.Sessoes[1] with { VersaoDaSessao = 9 }] };
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(pedido);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Contain(("sessoes[1].versaoDaSessao", SessaoDaBancaErrorCodes.AlteradaPorOutraPessoa));
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_SemAcesso_NaoLeSessoesNemPresencas()
    {
        _cenario.Agenda.Perder(Registrar);
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(Pedido());

        resultado.IsFailure.Should().BeTrue();
        await _cenario.Agenda.Agenda.DidNotReceiveWithAnyArgs().ObterNaBancaAsync(default, default, default);
        await _cenario.Agenda.Agenda.DidNotReceiveWithAnyArgs().ListarPresencasAsync(default, default!, default);
        await _cenario.Agenda.Agenda.DidNotReceiveWithAnyArgs().ListarRegistrosDaSessaoAsync(default, default);
        await ConferirSemGravacaoAsync();
    }

    [Fact]
    public async Task Handle_ConflitoAoSalvar_DescartaORastreamento()
    {
        _cenario.Agenda.FalharAoGravar(new DbUpdateConcurrencyException());
        Result<IReadOnlyList<SessaoDaBancaGravadaDto>> resultado = await RegistrarAsync(Pedido());

        resultado.Error!.Code.Should().Be(SessaoDaBancaErrorCodes.AlteradaPorOutraPessoa);
        await _cenario.Agenda.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        _cenario.Agenda.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private RegistrarPresencasDaChamadaCommand Pedido() => new(_cenario.Agenda.Banca.ProcessoSeletivoId, _cenario.Agenda.Acesso,
        _cenario.Agenda.Banca.ChamadaId, [new(_primeira.Id, _primeira.VersaoDaSessao, [Presente(_pessoaDaPrimeira)]),
            new(_segunda.Id, _segunda.VersaoDaSessao, [Presente(_pessoaDaSegunda)])], null);

    private SessaoAgendada SessaoDeOutraChamada()
    {
        CenarioDaAgendaDeTeste agenda = _cenario.Agenda;
        BancaNaChamada banca = new(agenda.Banca.ProcessoSeletivoId, agenda.Banca.BancaId, Guid.CreateVersion7());
        AvaliacaoNaAgenda avaliacao = new(Guid.CreateVersion7(), Guid.CreateVersion7(), banca.BancaId, banca.ChamadaId, null);
        ParticipantePedido pessoa = new(avaliacao.ConvocacaoId, null);
        DadosDaSessaoNoPedido dados = CenarioDaAgendaDeTeste.Presencial;
        DateTimeOffset inicio = dados.Inicio!.Value;
        SessaoPedida pedida = new(new(inicio, dados.Termino), dados.Local);
        RegrasDaChamada regras = new(agenda.VersaoDaChamada.Id, FormaDaSessao.Presencial,
            PrimeiroDiaPermitido.DepoisDoEnvio(inicio.AddDays(-1), TimeZoneInfo.Utc), new(agenda.ComposicaoCompleta(), null));
        Result<AgendamentoConferido> conferida = SessaoAgendada.ConferirAgendamento(banca, pedida, new([pessoa], false), [avaliacao], regras, [], inicio.AddDays(-2));
        return SessaoAgendada.Agendar(conferida.Value!, null, CenarioDaAgendaDeTeste.Presidencia).Sessao;
    }

    private Task<Result<IReadOnlyList<SessaoDaBancaGravadaDto>>> RegistrarAsync(RegistrarPresencasDaChamadaCommand pedido)
    {
        CenarioDaAgendaDeTeste agenda = _cenario.Agenda;
        LeituraParaRegistrarPresencas leitura = new(_cenario.SituacaoDaBanca(), _cenario.MotivosDaFalta(), agenda.Agenda, agenda.Chamadas(), _cenario.Tolerancias());
        RegistroDasPresencas registro = new(new(agenda.SobTrava(), agenda.Agenda), leitura, agenda.Agenda, new(agenda.Unidade));
        return RegistrarPresencasDaChamadaCommandHandler.Handle(pedido, new(_cenario.Cifrador), agenda.Travas(),
            new(agenda.SobTrava(), agenda.Agenda, leitura, registro, new(agenda.Unidade)), agenda.Autoria(), CancellationToken.None);
    }

    private async Task ConferirSemGravacaoAsync()
    {
        _cenario.Agenda.Presencas.Registros.Should().BeEmpty();
        await _cenario.Agenda.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}

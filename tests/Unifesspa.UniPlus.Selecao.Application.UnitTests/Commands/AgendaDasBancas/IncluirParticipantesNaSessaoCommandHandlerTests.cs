namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.ConferenciaDaAgendaDeTeste;

public sealed class IncluirParticipantesNaSessaoCommandHandlerTests
{
    private static readonly (string? Campo, string Codigo)[] SequenciaDoContrato =
    [
        ("participantes[4].convocacaoId", CodigosDeValidacao.Regra),
        ("participantes[3].convocacaoId", SessaoDaBancaErrorCodes.ParticipanteForaDaChamada),
        (null, SessaoDaBancaErrorCodes.AntesDoDiaPermitido),
        ("participantes", SessaoDaBancaErrorCodes.VideoconferenciaComVariasPessoas),
        ("participantes[2].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipacaoMudou),
        ("participantes[0].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipanteIndisponivel),
        ("participantes[1].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipanteIndisponivel),
    ];

    [Fact]
    public async Task Handle_PessoaNovaEPessoaDeOutraSessao_GravaAsDuasEAumentaAsDuasVersoes()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada destino = cenario.NovaSessao().Sessao;
        (SessaoAgendada origem, ParticipantePedido deOutra) = cenario.NovaSessao();
        ParticipantePedido nova = cenario.NovaPessoa();
        IReadOnlyCollection<ParticipanteDaSessao>? gravados = null;
        cenario.Agenda.Adicionar(Arg.Do<IReadOnlyCollection<ParticipanteDaSessao>>(participantes => gravados = participantes));

        Result<SessaoDaBancaGravadaDto> resultado = await cenario.IncluirAsync(destino, nova, deOutra);

        resultado.Value.Should().Be(new SessaoDaBancaGravadaDto(destino.Id, 2));
        origem.VersaoDaSessao.Should().Be(2);
        gravados!.Select(participante => (participante.SessaoId, participante.AvaliacaoId, participante.ParticipacaoAnteriorId)).Should().Equal(
            (destino.Id, cenario.AvaliacaoDe(nova), null), (destino.Id, cenario.AvaliacaoDe(deOutra), deOutra.ParticipacaoAnteriorId));
        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PessoaDeOutraSessao_BloqueiaODestinoEAOrigemJuntosAntesDasAvaliacoes()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada destino = cenario.NovaSessao().Sessao;
        (SessaoAgendada origem, ParticipantePedido pessoa) = cenario.NovaSessao();

        await cenario.IncluirAsync(destino, pessoa);

        ConferirAOrdem(cenario, destino.Id, origem.Id);
    }

    private static void ConferirAOrdem(CenarioDaAgendaDeTeste cenario, Guid destinoId, Guid origemId) =>
        Received.InOrder(() =>
        {
            _ = cenario.Composicoes.TravarParaDecidirAsync(cenario.Banca.ProcessoSeletivoId, cenario.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = cenario.Agenda.TravarSessoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2 && ids.Contains(destinoId) && ids.Contains(origemId)),
                cenario.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = cenario.Avaliacoes.TravarAsync(Arg.Any<IReadOnlyCollection<Guid>>(), cenario.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = cenario.Relogio.GetUtcNow();
            _ = cenario.Agenda.ObterNaBancaAsync(destinoId, cenario.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = cenario.Agenda.ListarAvaliacoesNaAgendaAsync(cenario.Banca, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });

    [Fact(DisplayName = "As recusas do pedido, da sessão e das pessoas vêm juntas, na ordem do contrato")]
    public async Task Handle_TudoErradoNaVideoconferencia_DevolveASequenciaCompleta()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        (SessaoAgendada destino, ParticipantePedido jaEsta) = cenario.NovaSessao(Videoconferencia);
        ParticipantePedido emAndamento = cenario.PessoaDeSessaoEmAndamento();
        (_, ParticipantePedido comSessao) = cenario.NovaSessao();
        cenario.TerminarOEnvioEm(InstanteEmBelem.Em(2027, 2, 5, 23, 59));

        await ConferirSemGravarAsync(cenario,
            await cenario.IncluirAsync(destino, jaEsta, emAndamento, comSessao with { ParticipacaoAnteriorId = Guid.CreateVersion7() }, new(Guid.CreateVersion7(), null), jaEsta),
            SequenciaDoContrato);
    }

    [Theory]
    [InlineData(0, CodigosDeValidacao.Obrigatorio)]
    [InlineData(101, CodigosDeValidacao.Tamanho)]
    public async Task Handle_QuantidadeRecusada_NaoConsultaNemBloqueiaAsPessoas(int quantidade, string codigo)
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada destino = cenario.NovaSessao().Sessao;

        await ConferirSemGravarAsync(cenario, await cenario.IncluirAsync(destino, [.. Enumerable.Range(0, quantidade).Select(_ => cenario.NovaPessoa())]),
            ("participantes", codigo));

        await cenario.Avaliacoes.DidNotReceive().TravarAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await cenario.Agenda.DidNotReceive()
            .ListarAvaliacoesNaAgendaAsync(Arg.Any<BancaNaChamada>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SessaoQueJaComecou_RecusaSoIsso()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada destino = cenario.NovaSessao().Sessao;
        cenario.PassarOTempoAte(Inicio);

        await ConferirSemGravarAsync(cenario, await cenario.IncluirAsync(destino, null), (null, SessaoDaBancaErrorCodes.JaIniciada));
    }

    [Fact(DisplayName = "A sala da videoconferência que já foi de uma pessoa não recebe outra")]
    public async Task Handle_VideoconferenciaQueJaFoiDeOutraPessoa_Recusa()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada destino = cenario.NovaSessao(Videoconferencia).Sessao;

        await ConferirSemGravarAsync(cenario, await cenario.IncluirAsync(destino, cenario.NovaPessoa()),
            ("participantes", SessaoDaBancaErrorCodes.VideoconferenciaComVariasPessoas));
    }

    [Fact]
    public async Task Handle_VersaoSessaoEPrecondicao_RecusaUmaDeCadaVezNaOrdem()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada destino = cenario.NovaSessao().Sessao;
        PrecondicaoIfMatch antiga = PrecondicaoIfMatch.DeTags(["\"9\""]);
        await ConferirSemGravarAsync(cenario, await cenario.IncluirComPrecondicaoAsync(destino, antiga), (null, SessaoDaBancaErrorCodes.PrecondicaoFalhou));

        cenario.Agenda.ObterNaBancaAsync(destino.Id, cenario.Banca.BancaId, Arg.Any<CancellationToken>()).Returns((SessaoAgendada?)null);
        await ConferirSemGravarAsync(cenario, await cenario.IncluirComPrecondicaoAsync(destino, antiga), (null, SessaoDaBancaErrorCodes.NaoEncontrada));

        cenario.EntrarEmVigorOutraVersao();
        await ConferirSemGravarAsync(cenario, await cenario.IncluirComPrecondicaoAsync(destino, antiga), (null, AtoDaBancaErrorCodes.ConfiguracaoMudou));
    }

    [Theory(DisplayName = "Na disputa, a sessão que mudou recusa a versão lida, e a participação que mudou recusa a pessoa")]
    [InlineData(null, SessaoDaBancaErrorCodes.PrecondicaoFalhou)]
    [InlineData("ux_participantes_da_sessao_primeira", SessaoDaBancaErrorCodes.ParticipacaoMudou)]
    [InlineData("ux_participantes_da_sessao_anterior", SessaoDaBancaErrorCodes.ParticipacaoMudou)]
    public async Task Handle_OutraPessoaGravaAntes_DescartaERecusa(string? indice, string codigo)
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada destino = cenario.NovaSessao().Sessao;
        cenario.FalharAoGravar(indice is null
            ? new DbUpdateConcurrencyException() : new DbUpdateException("repetição de teste", new RepeticaoNoIndiceUnicoDeTeste(indice)));

        Result<SessaoDaBancaGravadaDto> resultado = await cenario.IncluirAsync(destino, cenario.NovaPessoa());

        resultado.Error!.Code.Should().Be(codigo);
        cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }
}

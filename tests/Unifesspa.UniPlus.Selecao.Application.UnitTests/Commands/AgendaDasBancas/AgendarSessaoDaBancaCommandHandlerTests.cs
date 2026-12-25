namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.ConferenciaDaAgendaDeTeste;

public sealed class AgendarSessaoDaBancaCommandHandlerTests
{
    [Fact]
    public async Task Handle_PresencialComDuasPessoas_GravaASessaoEUmaParticipacaoDeCada()
    {
        CenarioDaAgendaDeTeste cenario = new();
        ParticipantePedido[] pessoas = [cenario.NovaPessoa(), cenario.NovaPessoa()];
        (Func<SessaoAgendada> sessao, Func<IReadOnlyCollection<ParticipanteDaSessao>> participantes) = Capturar(cenario);

        Result<SessaoDaBancaGravadaDto> resultado = await cenario.AgendarAsync(Presencial, pessoas);

        resultado.Value.Should().Be(new SessaoDaBancaGravadaDto(sessao().Id, 1));
        (sessao().ProcessoSeletivoId, sessao().BancaId, sessao().ChamadaId, sessao().VersaoConfiguracaoId, sessao().Forma)
            .Should().Be((cenario.Banca.ProcessoSeletivoId, cenario.Banca.BancaId, cenario.Banca.ChamadaId, cenario.VersaoDaChamada.Id, FormaDaSessao.Presencial));
        (sessao().AgendadaPorContaId, sessao().AgendadaEm).Should().Be((Presidencia.ContaId, Instante));
        participantes().Select(participante => participante.AvaliacaoId).Should().Equal(pessoas.Select(cenario.AvaliacaoDe));
        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Presencial: vale o local informado; sem ele, o do cadastro da banca e, sem este, o do edital")]
    [InlineData(Local, "Bloco do cadastro", Local)]
    [InlineData(null, "Bloco do cadastro", "Bloco do cadastro")]
    [InlineData("   ", "Bloco do cadastro", "Bloco do cadastro")]
    [InlineData(null, null, LocalDoEdital)]
    public async Task Handle_Presencial_GravaOLocalQueVale(string? informado, string? doCadastro, string gravado)
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.CadastrarOLocal(doCadastro);
        (Func<SessaoAgendada> sessao, _) = Capturar(cenario);

        (await cenario.AgendarAsync(Presencial with { Local = informado }, cenario.NovaPessoa())).IsSuccess.Should().BeTrue();

        sessao().Local.Should().Be(gravado);
    }

    [Fact(DisplayName = "Banca sem cadastro e pedido sem local: a sessão fica com o local do edital")]
    public async Task Handle_BancaSemCadastro_GravaOLocalDoEdital()
    {
        CenarioDaAgendaDeTeste cenario = new();
        (Func<SessaoAgendada> sessao, _) = Capturar(cenario);

        (await cenario.AgendarAsync(Presencial with { Local = null }, cenario.NovaPessoa())).IsSuccess.Should().BeTrue();

        sessao().Local.Should().Be(LocalDoEdital);
    }

    [Fact(DisplayName = "Videoconferência não recebe o local do cadastro")]
    public async Task Handle_Videoconferencia_FicaSemLocal()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        cenario.CadastrarOLocal("Bloco do cadastro");
        (Func<SessaoAgendada> sessao, _) = Capturar(cenario);

        (await cenario.AgendarAsync(Videoconferencia, cenario.NovaPessoa())).IsSuccess.Should().BeTrue();

        sessao().Local.Should().BeNull();
    }

    [Fact]
    public async Task Handle_PessoaDeOutraSessao_CitaAAnteriorEAumentaAVersaoDaOrigem()
    {
        CenarioDaAgendaDeTeste cenario = new();
        (SessaoAgendada origem, ParticipantePedido pessoa) = cenario.NovaSessao();
        (_, Func<IReadOnlyCollection<ParticipanteDaSessao>> participantes) = Capturar(cenario);

        (await cenario.AgendarAsync(Presencial, pessoa)).IsSuccess.Should().BeTrue();

        participantes().Single().ParticipacaoAnteriorId.Should().Be(pessoa.ParticipacaoAnteriorId);
        origem.VersaoDaSessao.Should().Be(2);
    }

    [Fact(DisplayName = "O relógio e as leituras que decidem vêm depois dos bloqueios")]
    public async Task Handle_PessoaDeOutraSessao_BloqueiaABancaASessaoEAAvaliacaoNestaOrdem()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        (SessaoAgendada origem, ParticipantePedido pessoa) = cenario.NovaSessao(Videoconferencia);

        await cenario.AgendarAsync(Videoconferencia, pessoa);

        ConferirAOrdem(cenario, origem.Id, cenario.AvaliacaoDe(pessoa));
    }

    private static void ConferirAOrdem(CenarioDaAgendaDeTeste cenario, Guid origemId, Guid avaliacaoId) =>
        Received.InOrder(() =>
        {
            _ = cenario.Composicoes.TravarParaDecidirAsync(cenario.Banca.ProcessoSeletivoId, cenario.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = cenario.Agenda.TravarSessoesAsync(Contendo(origemId), cenario.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = cenario.Avaliacoes.TravarAsync(Contendo(avaliacaoId), cenario.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = cenario.Relogio.GetUtcNow();
            _ = cenario.Processos.ObterVersaoVigenteAsync(cenario.Banca.ProcessoSeletivoId, Instante, Arg.Any<CancellationToken>());
            _ = cenario.Agenda.ListarAvaliacoesNaAgendaAsync(cenario.Banca, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });

    [Fact]
    public async Task Handle_OutraPessoaGravaAntes_DescartaERecusa()
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.FalharAoGravar(new DbUpdateConcurrencyException());

        Result<SessaoDaBancaGravadaDto> resultado = await cenario.AgendarAsync(Presencial, cenario.NovaPessoa());

        resultado.Error!.Code.Should().Be(SessaoDaBancaErrorCodes.ParticipacaoMudou);
        cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Theory]
    [InlineData("ux_participantes_da_sessao_primeira")]
    [InlineData("ux_participantes_da_sessao_anterior")]
    public async Task Handle_ParticipacaoRepetidaNoBanco_DescartaERecusa(string indice)
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.FalharAoGravar(new DbUpdateException("repetição de teste", new RepeticaoNoIndiceUnicoDeTeste(indice)));

        Result<SessaoDaBancaGravadaDto> resultado = await cenario.AgendarAsync(Presencial, cenario.NovaPessoa());

        resultado.Error!.Code.Should().Be(SessaoDaBancaErrorCodes.ParticipacaoMudou);
        cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Handle_OutraFalhaDoBanco_Propaga()
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.FalharAoGravar(new DbUpdateException("falha de teste", new RepeticaoNoIndiceUnicoDeTeste("ux_de_outra_tabela")));

        await cenario.Invoking(c => c.AgendarAsync(Presencial, c.NovaPessoa())).Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Handle_ChamadaQueOIngressoNaoPublicou_LancaPorInconsistencia()
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.ChamadasPublicadas.DoProcessoAsync(default, default).ReturnsForAnyArgs(_ => []);

        await cenario.Invoking(c => c.AgendarAsync(Presencial, c.NovaPessoa())).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Ler_FusoInstitucionalIndisponivel_LancaEmVezDePresumirOPrazo()
    {
        CenarioDaAgendaDeTeste cenario = new();

        await cenario.Chamadas(new ResolvedorFusoIndisponivelDeTeste()).Invoking(leitura => leitura.LerAsync(cenario.Banca, CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Handle_VersaoVigenteMudouNaEspera_RecusaSoIsso()
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.EntrarEmVigorOutraVersao();

        await ConferirSemGravarAsync(cenario, await cenario.AgendarNaChamadaAsync(null, new DadosDaSessaoNoPedido(null, null, null)),
            (null, AtoDaBancaErrorCodes.ConfiguracaoMudou));
    }

    private static IReadOnlyCollection<Guid> Contendo(Guid id) => Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { id }));

    private static (Func<SessaoAgendada> Sessao, Func<IReadOnlyCollection<ParticipanteDaSessao>> Participantes) Capturar(CenarioDaAgendaDeTeste cenario)
    {
        (SessaoAgendada? sessao, IReadOnlyCollection<ParticipanteDaSessao>? participantes) = (null, null);
        cenario.Agenda.Adicionar(Arg.Do<SessaoAgendada>(gravada => sessao = gravada), Arg.Do<IReadOnlyCollection<ParticipanteDaSessao>>(gravados => participantes = gravados));
        return (() => sessao!, () => participantes!);
    }
}

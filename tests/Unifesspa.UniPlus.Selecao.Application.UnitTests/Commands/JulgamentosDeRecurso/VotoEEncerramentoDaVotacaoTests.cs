namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O voto e o encerramento da votação: o que cada um grava, as recusas que saem juntas e o conflito com outro ato.</summary>
public sealed class VotoEEncerramentoDaVotacaoTests
{
    private readonly CenarioDaBancaQueJulga _cenario = new();

    [Fact(DisplayName = "O voto fica em nome de quem fez o pedido, no instante lido depois das travas, e não encerra a votação")]
    public async Task Voto_Registrado()
    {
        _cenario.Propor();
        _cenario.Atua(_cenario.Integrante);

        ReciboDoVotoDto recibo = (await _cenario.VotarAsync("DESFAVORAVEL")).ValorEsperado();

        VotoDoJulgamento voto = VotosDaVotacao.QueContam(_cenario.Julgamento.PropostaAtual!.Votos).Should().ContainSingle().Subject;
        recibo.Should().Be(new ReciboDoVotoDto(voto.Id, VotacaoEncerrada: false));
        (voto.LugarId, voto.RegistradoPorContaId, voto.Sentido, voto.RegistradoEm)
            .Should().Be((_cenario.Integrante.Id, "integrante", SentidoDoMotivo.Desfavoravel, _cenario.Relogio.GetUtcNow()));
    }

    [Fact(DisplayName = "Todas as recusas independentes do voto saem juntas, e nada é gravado")]
    public async Task Voto_RecusasJuntas()
    {
        _cenario.Banca.Revogar(_cenario.Vice, dia: 0);
        _cenario.Atua(_cenario.Vice);
        _cenario.Receber(BancaDeTeste.Dia(5));

        Result<ReciboDoVotoDto> resultado = await _cenario.VotarAsync("TALVEZ");

        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("sentido", VotacaoDaBancaErrorCodes.SentidoInvalido),
            (null, JulgamentoDeRecursoErrorCodes.PrazoEmCurso),
            (null, VotacaoDaBancaErrorCodes.DesignacaoIncompleta),
            (null, VotacaoDaBancaErrorCodes.SemLugar),
            (null, JulgamentoDeRecursoErrorCodes.VotoSemProposta));
        _cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "Sentido ausente ou escrito de outro jeito não é voto")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("favoravel")]
    [InlineData("1")]
    public async Task Voto_SentidoForaDoContrato(string? sentido)
    {
        _cenario.Propor();

        (await _cenario.VotarAsync(sentido)).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(VotacaoDaBancaErrorCodes.SentidoInvalido);
    }

    [Fact(DisplayName = "Com quórum e maioria, quem conduz encerra, e o encerramento fica em nome dela")]
    public async Task Encerramento_Registrado()
    {
        _cenario.Propor();
        await _cenario.VotarAsync(_cenario.Integrante, "FAVORAVEL");
        await _cenario.VotarAsync(_cenario.Presidencia, "FAVORAVEL");
        _cenario.Atua(_cenario.Vice);

        ReciboDoEncerramentoDaVotacaoDto recibo = (await _cenario.EncerrarAsync()).ValorEsperado();

        VotacaoDoJulgamento votacao = _cenario.Julgamento.PropostaAtual!.Votacao!;
        (votacao.Id, votacao.SentidoApurado, votacao.EncerradaPorContaId).Should().Be((recibo.Id, SentidoDoMotivo.Favoravel, "vice"));
    }

    [Fact(DisplayName = "Encerrar com um voto diz quantos faltam, e a votação continua aberta")]
    public async Task Encerramento_SemQuorum()
    {
        _cenario.Propor();
        await _cenario.VotarAsync(_cenario.Presidencia, "FAVORAVEL");
        _cenario.UnidadeDeTrabalho.ClearReceivedCalls();

        DomainError recusa = (await _cenario.EncerrarAsync()).Errors.Should().ContainSingle().Subject.Error;

        recusa.Code.Should().Be(VotacaoDaBancaErrorCodes.FaltamVotos);
        recusa.Message.Should().Contain("Falta 1 voto");
        _cenario.Julgamento.PropostaAtual!.Votacao.Should().BeNull();
        _cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "No empate, o encerramento espera o voto da presidência, que desempata")]
    public async Task Encerramento_EmpateSemAPresidencia()
    {
        _cenario.Propor();
        await _cenario.VotarAsync(_cenario.Vice, "FAVORAVEL");
        await _cenario.VotarAsync(_cenario.Integrante, "DESFAVORAVEL");

        (await _cenario.EncerrarAsync()).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(VotacaoDaBancaErrorCodes.VotosInsuficientesParaEncerrar);

        await _cenario.VotarAsync(_cenario.Presidencia, "DESFAVORAVEL");
        (await _cenario.EncerrarAsync()).IsSuccess.Should().BeTrue();
        _cenario.Julgamento.PropostaAtual!.Votacao!.SentidoApurado.Should().Be(SentidoDoMotivo.Desfavoravel);
    }

    [Fact(DisplayName = "As recusas independentes do encerramento saem juntas")]
    public async Task Encerramento_RecusasJuntas()
    {
        _cenario.Propor();
        _cenario.Banca.Revogar(_cenario.Vice, dia: 0);
        _cenario.Receber(BancaDeTeste.Dia(5));

        (await _cenario.EncerrarAsync()).Errors.Select(static recusa => recusa.Error.Code).Should().Equal(
            JulgamentoDeRecursoErrorCodes.PrazoEmCurso, VotacaoDaBancaErrorCodes.DesignacaoIncompleta, VotacaoDaBancaErrorCodes.FaltamVotos);
    }

    [Theory(DisplayName = "Se outro ato gravou antes, o voto vira conflito e o que não foi gravado é descartado")]
    [InlineData(IJulgamentosDeRecurso.ChaveDoLugarDoVoto)]
    [InlineData(IJulgamentosDeRecurso.ChaveDaVotacaoDaProposta)]
    [InlineData(null)]
    public async Task OutroAtoGravouAntes_Conflito(string? chave)
    {
        _cenario.Propor();
        FalharAoGravar(chave is null ? new DbUpdateConcurrencyException("erro") : Violacao(chave));

        Result<ReciboDoVotoDto> resultado = await _cenario.VotarAsync("FAVORAVEL");

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("uniplus.concorrencia.conflito");
        _cenario.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "A falha de gravação que não vem de outro ato segue como falha")]
    public async Task OutraFalhaDeGravacao_Propaga()
    {
        _cenario.Propor();
        FalharAoGravar(Violacao("ck_votos_do_julgamento_de_teste"));

        Func<Task> votar = () => _cenario.VotarAsync("FAVORAVEL");

        await votar.Should().ThrowAsync<DbUpdateException>();
        _cenario.UnidadeDeTrabalho.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }

    private void FalharAoGravar(Exception falha) =>
        _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task>(_ => throw falha);

    private static DbUpdateException Violacao(string chave) =>
        new("erro", new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: chave));
}

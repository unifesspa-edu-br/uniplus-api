namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O registro da proposta pela banca: o que grava, as recusas que saem juntas e o conflito com outro ato.</summary>
public sealed class RegistroDaPropostaDoJulgamentoTests
{
    private readonly CenarioDaBancaQueJulga _cenario = new();

    [Fact(DisplayName = "A proposta fica sem melhora do resultado, em nome de quem conduz, no instante lido depois das travas")]
    public async Task Proposta_Registrada()
    {
        ReciboDaPropostaDoJulgamentoDto recibo = (await _cenario.RegistrarPropostaAsync()).ValorEsperado();

        PropostaDoJulgamento proposta = _cenario.Julgamento.PropostaAtual!;
        recibo.Should().Be(new ReciboDaPropostaDoJulgamentoDto(proposta.Id, Melhora: false));
        (proposta.ItemMelhora, proposta.RegistradaPor, proposta.RegistradaPorNome, proposta.RegistradaEm)
            .Should().Be((false, "presidencia", "Pessoa de Teste presidencia", _cenario.Relogio.GetUtcNow()));
        await _cenario.Acesso.Received(1).AvaliarAsync(
            PermissaoSelecao.RecursosPresidirJulgamento.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        await _cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A proposta nova substitui a que está em votação, e os votos da anterior não valem para ela")]
    public async Task VotacaoAberta_Substitui()
    {
        Guid anterior = _cenario.Propor().Id;
        await _cenario.VotarAsync(_cenario.Integrante, "FAVORAVEL");
        _cenario.Atua(_cenario.Presidencia);

        ReciboDaPropostaDoJulgamentoDto recibo = (await _cenario.RegistrarPropostaAsync()).ValorEsperado();

        _cenario.Julgamento.PropostaAtual!.Id.Should().Be(recibo.Id);
        VotosDaVotacao.QueContam(_cenario.Julgamento.PropostaAtual.Votos).Should().BeEmpty();
        (await _cenario.VotarAsync("FAVORAVEL", propostaId: anterior)).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.PropostaMudou);
    }

    [Fact(DisplayName = "As recusas independentes do registro da proposta saem juntas, e nada é gravado")]
    public async Task RecusasJuntas()
    {
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);
        _cenario.Receber(BancaDeTeste.Dia(5));
        _cenario.UnidadeDeTrabalho.ClearReceivedCalls();

        Result<ReciboDaPropostaDoJulgamentoDto> resultado = await _cenario.RegistrarPropostaAsync();

        resultado.Errors.Select(static recusa => recusa.Error.Code).Should().Equal(
            JulgamentoDeRecursoErrorCodes.PrazoEmCurso, JulgamentoDeRecursoErrorCodes.VotacaoEncerrada);
        _cenario.Julgamento.Propostas.Should().ContainSingle();
        _cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca comparada com a do julgamento é a do acesso conferido, e a outra não registra proposta")]
    public async Task BancaDoAcessoEOutra_NaoEncontrado()
    {
        BancaDeTeste outra = new();
        outra.Titular("presidencia", FuncaoNaBanca.Presidencia);
        _cenario.Composicoes.ObterDaBancaAsync(outra.Id, Arg.Any<CancellationToken>()).Returns(outra.Composicao);
        VinculosDaBanca vinculos = _cenario.Ato.Vinculos;
        AtoAutorizadoDaBanca deOutra = new(_cenario.Ato.VersaoConfiguracaoId, _cenario.Ato.Fase, _cenario.Ato.TipoFaseOrigemId,
            VinculosDaBanca.From(vinculos.FaseId, outra.Id, null, _cenario.VersaoRegente.Id).ValorEsperado());
        _cenario.Julgamentos.ObterAsync(default, default, default, default).ReturnsForAnyArgs(_cenario.Julgamento);

        Result<ReciboDaPropostaDoJulgamentoDto> resultado = await _cenario.RegistrarPropostaAsync(deOutra);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado);
        _cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Se outra proposta gravou antes com o mesmo número, o registro vira conflito e o que não foi gravado é descartado")]
    public async Task NumeroRepetido_Conflito()
    {
        DbUpdateException violacao = new("erro",
            new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: IJulgamentosDeRecurso.ChaveDoNumeroDaProposta));
        _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task>(_ => throw violacao);

        Result<ReciboDaPropostaDoJulgamentoDto> resultado = await _cenario.RegistrarPropostaAsync();

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("uniplus.concorrencia.conflito");
        _cenario.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Onde uma só pessoa decide, propor, devolver e decidir pedem a permissão de julgar e o recurso com quem faz o pedido, e a
/// decisão se grava sem votação.
/// </summary>
public sealed class DecisaoPorUmaSoPessoaTests
{
    [Fact(DisplayName = "O titular comum com o recurso propõe e decide, com a permissão de julgar, e a decisão se grava sem votação")]
    public async Task TitularComum_ProponeEDecide()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        cenario.Escolher(motivo);
        cenario.Atua(cenario.Integrante);
        cenario.Negar(PermissaoSelecao.RecursosPresidirJulgamento);

        cenario.Entregar(cenario.Integrante);
        (await cenario.RegistrarPropostaAsync()).IsSuccess.Should().BeTrue();
        (await cenario.DevolverAsync()).IsSuccess.Should().BeTrue();
        (await cenario.RegistrarPropostaAsync()).IsSuccess.Should().BeTrue();
        (await cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).IsSuccess.Should().BeTrue();

        ConferirDecisaoSemVotacao(cenario.Julgamento.Decisao!);
        await ConferirSoAPermissaoDeJulgarAsync(cenario, pedidos: 4);
    }

    private static void ConferirDecisaoSemVotacao(DecisaoDeRecurso decisao) =>
        (decisao.VotacaoId, decisao.Sentido, decisao.DecididaPorContaId, decisao.Justificativa)
            .Should().Be((null, SentidoDoMotivo.Desfavoravel, "integrante", CenarioDaBancaQueJulga.JustificativaCifrada));

    private static async Task ConferirSoAPermissaoDeJulgarAsync(CenarioDaBancaQueJulga cenario, int pedidos)
    {
        await cenario.Acesso.Received(pedidos).AvaliarAsync(
            PermissaoSelecao.RecursosJulgar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).ConfigureAwait(true);
        await cenario.Acesso.DidNotReceive().AvaliarAsync(
            PermissaoSelecao.RecursosPresidirJulgamento.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).ConfigureAwait(true);
    }

    [Fact(DisplayName = "Votar e encerrar são recusados porque não há votação, e nada é gravado")]
    public async Task VotarEEncerrar_Recusados()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        cenario.Propor();

        List<IReadOnlyList<FieldError>> recusas =
            [(await cenario.VotarAsync("FAVORAVEL")).Errors, (await cenario.EncerrarAsync()).Errors];

        recusas.Should().AllSatisfy(erros => erros.Should().ContainSingle()
            .Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.BancaSemVotacao));
        cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O deferimento sem melhora é recusado, e nada é cifrado nem gravado")]
    public async Task FavoravelSemMelhora_Recusa()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa(TipoMotivoDeDecisao.Classificacao);
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(SentidoDoMotivo.Favoravel);
        cenario.Escolher(motivo);
        cenario.Entregar(cenario.Presidencia);
        cenario.Propor();

        (await cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora);

        cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
        cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "Quando a versão vigente e a que rege decidem de formas diferentes, propor, devolver e decidir pedem as duas permissões")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FormasDiferentes_PedemAsDuasPermissoes(bool vigenteDeUmaSoPessoa)
    {
        CenarioDaBancaQueJulga cenario = vigenteDeUmaSoPessoa ? new() : CenarioDaBancaQueJulga.DeUmaSoPessoa();
        cenario.Ato = cenario.Ato with { UmaSoPessoaDecide = vigenteDeUmaSoPessoa };
        cenario.Propor();
        cenario.Negar(vigenteDeUmaSoPessoa ? PermissaoSelecao.RecursosPresidirJulgamento : PermissaoSelecao.RecursosJulgar);

        List<IReadOnlyList<FieldError>> recusas = [(await cenario.RegistrarPropostaAsync()).Errors, (await cenario.DevolverAsync()).Errors,
            (await cenario.DecidirAsync(Guid.CreateVersion7())).Errors];

        recusas.Should().AllSatisfy(erros => erros.Should().ContainSingle().Which.Error.Code.Should().Be(AtoDaBancaErrorCodes.DesignacaoMudou));
        cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }
}

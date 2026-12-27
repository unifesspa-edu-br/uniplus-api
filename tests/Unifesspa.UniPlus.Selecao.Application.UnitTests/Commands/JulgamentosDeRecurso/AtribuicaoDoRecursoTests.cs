namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NSubstitute.ReturnsExtensions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Onde uma só pessoa decide, o recurso é assumido por quem julga ou atribuído por quem conduz a banca, e a recusa não cifra nem
/// grava nada.
/// </summary>
public sealed class AtribuicaoDoRecursoTests
{
    [Fact(DisplayName = "Quem julga assume o recurso livre, com a permissão de julgar, e a atribuição é gravada")]
    public async Task Assumir_Grava()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        cenario.Atua(cenario.Integrante);

        ReciboDaAssuncaoDoRecursoDto recibo = (await AssumirAsync(cenario)).ValorEsperado();

        AtribuicaoDoJulgamento vigente = cenario.Julgamento.AtribuicaoVigente!;
        (recibo.AtribuicaoId, vigente.DesignacaoId, vigente.Justificativa).Should().Be((vigente.Id, cenario.Integrante.Id, null));
        await cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await cenario.Acesso.Received(1).AvaliarAsync(
            PermissaoSelecao.RecursosJulgar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Quem não está mais em exercício na banca não assume")]
    public async Task Assumir_SemDesignacaoEmExercicio_Recusa()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        cenario.Designacoes.ObterEmExercicioAsync(
            Arg.Any<Guid>(), Arg.Any<PessoaDaBanca>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).ReturnsNull();

        ConferirRecusaSemGravar(cenario, (await AssumirAsync(cenario)).Errors, AtoDaBancaErrorCodes.DesignacaoMudou);
    }

    [Theory(DisplayName = "Na banca em que o edital não declara a escolha pelo avaliador, ninguém assume")]
    [InlineData("MANUAL")]
    [InlineData("AUTOMATICA")]
    [InlineData(null)]
    public async Task Assumir_SemEscolhaPeloAvaliador_Recusa(string? forma)
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa(forma: forma);

        ConferirRecusaSemGravar(cenario, (await AssumirAsync(cenario)).Errors, JulgamentoDeRecursoErrorCodes.NaoPermiteAssumir);
    }

    [Theory(DisplayName = "Se outra atribuição do recurso foi gravada antes, a assunção é recusada e o que não foi gravado é descartado")]
    [InlineData("ux_atribuicoes_do_julgamento_primeira")]
    [InlineData("ux_atribuicoes_do_julgamento_anterior")]
    public async Task Assumir_OutraGravouAntes_Descarta(string restricao)
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        GravarAntes(cenario, restricao);

        (await AssumirAsync(cenario)).Error!.Code.Should().Be(JulgamentoDeRecursoErrorCodes.JaAtribuido);
        cenario.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Quem conduz a banca passa o recurso, com a justificativa cifrada e a permissão de presidir o julgamento")]
    public async Task Atribuir_Grava()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa(forma: "MANUAL");
        AtribuicaoDoJulgamento primeira = (await AtribuirEsperandoAsync(cenario, cenario.Integrante.Id, vistaId: null));

        AtribuicaoDoJulgamento segunda = await AtribuirEsperandoAsync(cenario, cenario.Presidencia.Id, primeira.Id);

        (segunda.DesignacaoId, segunda.AtribuicaoAnteriorId, segunda.Justificativa)
            .Should().Be((cenario.Presidencia.Id, primeira.Id, CenarioDaBancaQueJulga.JustificativaCifrada));
        await cenario.UnidadeDeTrabalho.Received(2).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await cenario.Acesso.Received(2).AvaliarAsync(
            PermissaoSelecao.RecursosPresidirJulgamento.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Se outra atribuição do recurso foi gravada antes, quem atribui recebe que a atribuição mudou")]
    [InlineData("ux_atribuicoes_do_julgamento_primeira")]
    [InlineData("ux_atribuicoes_do_julgamento_anterior")]
    public async Task Atribuir_OutraGravouAntes_Descarta(string restricao)
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        GravarAntes(cenario, restricao);

        (await AtribuirAsync(cenario, cenario.Integrante.Id)).Error!.Code.Should().Be(JulgamentoDeRecursoErrorCodes.AtribuicaoMudou);
        cenario.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "As recusas do pedido, da pessoa escolhida e do julgamento saem juntas, e nada é cifrado nem gravado")]
    public async Task Atribuir_TodasAsRecusasSaemNaOrdem()
    {
        CenarioDaBancaQueJulga cenario = await DecididoPelaPresidenciaAsync();
        cenario.Designacoes.ObterEmExercicioAsync(CenarioDaBancaQueJulga.BancaId,
            Arg.Is<PessoaDaBanca>(pessoa => pessoa.ContaId == "presidencia"), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).ReturnsNull();
        cenario.Inscricoes
            .TemInscricaoEnviadaAsync(Arg.Any<string>(), "presidencia", Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        cenario.Atua(cenario.Vice);

        ConferirSequencia((await AtribuirAsync(cenario, cenario.Presidencia.Id, Guid.CreateVersion7(), justificativa: null)).Errors,
            AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida, AvaliacaoDaConvocacaoErrorCodes.DestinoIndisponivel,
            ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso, JulgamentoDeRecursoErrorCodes.JulgamentoConcluido,
            JulgamentoDeRecursoErrorCodes.AtribuicaoMudou, JulgamentoDeRecursoErrorCodes.JaAtribuido);
        ConferirSemCifrarNemGravar(cenario);
    }

    [Fact(DisplayName = "Sem a pessoa informada, a falta dela sai junto das demais recusas")]
    public async Task Atribuir_SemPessoaInformada_Acumula()
    {
        CenarioDaBancaQueJulga cenario = await DecididoPelaPresidenciaAsync();

        ConferirSequencia((await AtribuirAsync(cenario, designacaoId: null, justificativa: " ")).Errors,
            "uniplus.validacao.obrigatorio", AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida,
            JulgamentoDeRecursoErrorCodes.JulgamentoConcluido, JulgamentoDeRecursoErrorCodes.AtribuicaoMudou);
        ConferirSemCifrarNemGravar(cenario);
    }

    [Fact(DisplayName = "Na banca que vota, assumir e atribuir são recusados só porque há votação, sem consultar a pessoa escolhida")]
    public async Task BancaQueVota_Recusa()
    {
        CenarioDaBancaQueJulga cenario = new();

        ConferirSequencia((await AssumirAsync(cenario)).Errors, JulgamentoDeRecursoErrorCodes.BancaComVotacao);
        ConferirSequencia((await AtribuirAsync(cenario, designacaoId: null, justificativa: null)).Errors,
            JulgamentoDeRecursoErrorCodes.BancaComVotacao);

        await cenario.Designacoes.DidNotReceive()
            .ObterDaBancaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        ConferirSemCifrarNemGravar(cenario);
    }

    // A presidência propõe e decide pelos comandos; o que eles gravaram e cifraram não conta no que se confere depois.
    private static async Task<CenarioDaBancaQueJulga> DecididoPelaPresidenciaAsync()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        cenario.Escolher(motivo);
        cenario.Entregar(cenario.Presidencia);
        (await cenario.RegistrarPropostaAsync().ConfigureAwait(false)).ValorEsperado();
        (await cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId).ConfigureAwait(false)).ValorEsperado();
        cenario.Cifrador.ClearReceivedCalls();
        cenario.UnidadeDeTrabalho.ClearReceivedCalls();
        return cenario;
    }

    private static async Task<AtribuicaoDoJulgamento> AtribuirEsperandoAsync(CenarioDaBancaQueJulga cenario, Guid designacaoId, Guid? vistaId)
    {
        ReciboDaAtribuicaoDoRecursoDto recibo = (await AtribuirAsync(cenario, designacaoId, vistaId).ConfigureAwait(false)).ValorEsperado();
        AtribuicaoDoJulgamento vigente = cenario.Julgamento.AtribuicaoVigente!;
        recibo.AtribuicaoId.Should().Be(vigente.Id);
        return vigente;
    }

    private static Task<Result<ReciboDaAssuncaoDoRecursoDto>> AssumirAsync(CenarioDaBancaQueJulga cenario) =>
        AssumirRecursoDoJulgamentoCommandHandler.Handle(
            new(cenario.Alvo(julgamentoId: null)), cenario.SobTrava(), cenario.Gravacao(), CancellationToken.None);

    private static Task<Result<ReciboDaAtribuicaoDoRecursoDto>> AtribuirAsync(CenarioDaBancaQueJulga cenario, Guid? designacaoId,
        Guid? atribuicaoVistaId = null, string? justificativa = CenarioDaBancaQueJulga.Justificativa) =>
        AtribuirRecursoDoJulgamentoCommandHandler.Handle(
            new(cenario.Alvo(julgamentoId: null), designacaoId, atribuicaoVistaId, justificativa), cenario.SobTrava(),
            new ConferenciaDoDestino(cenario.Designacoes, cenario.Inscricoes), cenario.Cifrador, cenario.Gravacao(),
            CancellationToken.None);

    private static void GravarAntes(CenarioDaBancaQueJulga cenario, string restricao) =>
        cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateException("erro",
            new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: restricao)));

    private static void ConferirSequencia(IReadOnlyList<FieldError> erros, params string[] codigos) =>
        erros.Select(static erro => erro.Error.Code).Should().Equal(codigos);

    private static void ConferirSemCifrarNemGravar(CenarioDaBancaQueJulga cenario)
    {
        cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
        cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }

    private static void ConferirRecusaSemGravar(CenarioDaBancaQueJulga cenario, IReadOnlyList<FieldError> erros, string codigo)
    {
        erros.Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
        cenario.Julgamento.Atribuicoes.Should().BeEmpty();
        cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }
}

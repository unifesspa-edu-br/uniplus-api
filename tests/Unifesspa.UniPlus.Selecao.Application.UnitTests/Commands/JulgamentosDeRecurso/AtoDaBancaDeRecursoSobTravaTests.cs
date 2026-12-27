namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ReturnsExtensions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Antes de atuar, a banca passa pelas travas e pelas conferências sempre na mesma ordem. Cada conferência que recusa encerra o
/// pedido sozinha, e nada do julgamento é lido antes da versão e da designação.
/// </summary>
public sealed class AtoDaBancaDeRecursoSobTravaTests
{
    [Fact(DisplayName = "As travas vêm antes de qualquer leitura, o acesso vem antes do julgamento, e a gravação vem por último")]
    public async Task Ordem_TravasConferenciasLeituraEGravacao()
    {
        CenarioDaBancaQueJulga cenario = new();
        cenario.Propor();

        (await cenario.VotarAsync("FAVORAVEL")).IsSuccess.Should().BeTrue();

        Received.InOrder(() => AcessosNaOrdem(cenario));
    }

    [Fact(DisplayName = "Com outra versão do edital em vigor, o pedido é recusado sem conferir a designação nem ler o julgamento")]
    public async Task OutraVersaoEmVigor_Recusa()
    {
        CenarioDaBancaQueJulga cenario = new();
        cenario.Processos.ObterVersaoVigenteAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(RecursoContraAClassificacaoDoPsr.Edital(cenario.Julgamento.ProcessoSeletivoId, CenarioDaBancaQueJulga.EditalComABanca()));

        await ConferirRecusaSemLeituraAsync(cenario, AtoDaBancaErrorCodes.ConfiguracaoMudou);

        cenario.Acesso.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem versão do edital em vigor, o pedido é recusado como configuração que mudou")]
    public async Task SemVersaoEmVigor_Recusa()
    {
        CenarioDaBancaQueJulga cenario = new();
        cenario.Processos.ObterVersaoVigenteAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).ReturnsNull();

        await ConferirRecusaSemLeituraAsync(cenario, AtoDaBancaErrorCodes.ConfiguracaoMudou);
    }

    [Theory(DisplayName = "Quem perdeu o acesso enquanto esperava a trava é recusado antes da leitura do julgamento")]
    [InlineData(ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    public async Task AcessoPerdido_Recusa(ResultadoDoAcesso resultado)
    {
        CenarioDaBancaQueJulga cenario = new();
        cenario.Permitir(resultado);

        await ConferirRecusaSemLeituraAsync(cenario, AtoDaBancaErrorCodes.DesignacaoMudou);
    }

    [Fact(DisplayName = "O julgamento que não está com a banca não é encontrado")]
    public async Task JulgamentoDeOutraBanca_NaoEncontrado()
    {
        CenarioDaBancaQueJulga cenario = new();

        Result<ReciboDoVotoDto> resultado = await cenario.VotarAsync("FAVORAVEL", julgamentoId: Guid.CreateVersion7());

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado);
        await cenario.Prazos.DidNotReceive().ObterPrazosDasDecisoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "A banca que a versão do edital não tem e a que decide por ato individual não votam ainda")]
    [InlineData("fora da versão")]
    [InlineData("ato individual")]
    public async Task RegraQueNaoSeAplica_Recusa(string banca)
    {
        await ConferirRegraNaoAtendidaAsync(new(Edital(banca)));
    }

    [Fact(DisplayName = "A banca que impede quem avaliou de julgar o recurso não vota ainda, porque não se sabe quem avaliou")]
    public async Task ImpedeQuemAvaliou_Recusa()
    {
        IRegistroCodecsEnvelope leitura = Substitute.For<IRegistroCodecsEnvelope>();
        leitura.LeAVersao(Arg.Any<string>()).Returns(true);
        leitura.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(static pedido => ComImpedimento(pedido.Arg<VersaoConfiguracao>()));

        await ConferirRegraNaoAtendidaAsync(new(leituraDoEdital: leitura));
    }

    [Fact(DisplayName = "Encerrar confere de novo a permissão de conduzir, e não a de julgar")]
    public async Task Encerrar_ConfereAPermissaoDeConduzir()
    {
        CenarioDaBancaQueJulga cenario = new();

        await cenario.EncerrarAsync();

        await cenario.Acesso.Received(1).AvaliarAsync(
            PermissaoSelecao.RecursosPresidirJulgamento.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        cenario.Acesso.ReceivedCalls().Should().ContainSingle();
    }

    private static void AcessosNaOrdem(CenarioDaBancaQueJulga cenario)
    {
        Guid processo = cenario.Julgamento.ProcessoSeletivoId;
        _ = cenario.Processos.TravarSemImpedirLinhasFilhasAsync(processo, Arg.Any<CancellationToken>());
        _ = cenario.Composicoes.TravarParaDecidirAsync(processo, CenarioDaBancaQueJulga.BancaId, Arg.Any<CancellationToken>());
        _ = cenario.Processos.ObterVersaoVigenteAsync(processo, cenario.Relogio.GetUtcNow(), Arg.Any<CancellationToken>());
        _ = cenario.Acesso.AvaliarAsync(PermissaoSelecao.RecursosJulgar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        _ = cenario.Julgamentos.ObterAsync(processo, CenarioDaBancaQueJulga.BancaId, cenario.Julgamento.Id, Arg.Any<CancellationToken>());
        _ = cenario.Julgamentos.PrepararGravacaoAsync(cenario.Julgamento, Arg.Any<CancellationToken>());
        _ = cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private static async Task ConferirRecusaSemLeituraAsync(CenarioDaBancaQueJulga cenario, string codigo)
    {
        cenario.Propor();

        List<IReadOnlyList<FieldError>> recusas = [(await cenario.VotarAsync("FAVORAVEL")).Errors, (await cenario.EncerrarAsync()).Errors,
            (await cenario.DevolverAsync()).Errors, (await cenario.DecidirAsync(Guid.CreateVersion7())).Errors,
            (await cenario.RegistrarPropostaAsync()).Errors];

        recusas.Should().AllSatisfy(erros => erros.Should().ContainSingle().Which.Error.Code.Should().Be(codigo));
        cenario.Julgamentos.ReceivedCalls().Should().BeEmpty();
        cenario.Motivos.ReceivedCalls().Should().BeEmpty();
        cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }

    private static async Task ConferirRegraNaoAtendidaAsync(CenarioDaBancaQueJulga cenario)
    {
        cenario.Propor();

        Result<ReciboDoVotoDto> resultado = await cenario.VotarAsync("FAVORAVEL");

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada);
        VotosDaVotacao.QueContam(cenario.Julgamento.PropostaAtual!.Votos).Should().BeEmpty();
    }

    private static Result<EnvelopeReidratado> ComImpedimento(VersaoConfiguracao versao)
    {
        Result<EnvelopeReidratado> edital = new EnvelopeCodec().Reidratar(versao);
        edital.ValorEsperado().Configuracao.Cronograma.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas)
            .Single(static banca => banca.Id == CenarioDaBancaQueJulga.BancaId).DeclararImpedimentoDeQuemAvaliou(true);
        return edital;
    }

    private static byte[] Edital(string banca) => banca switch
    {
        "ato individual" => ComABanca(DecidirPorAtoIndividual),
        _ => RecursoContraAClassificacaoDoPsr.ComBancasDeRecurso(CenarioDoRecurso.BytesDoEdital(CenarioDoRecurso.Psr), Guid.CreateVersion7()),
    };

    private static void DecidirPorAtoIndividual(JsonNode banca)
    {
        JsonNode regra = banca["regraDeDeliberacao"]!;
        regra["modo"] = "ATO_INDIVIDUAL";
        foreach (string campo in new[] { "criterio", "desempate", "encerramento", "quorum" }) { regra[campo] = null; }
    }

    private static byte[] ComABanca(Action<JsonNode> alterar)
    {
        JsonObject edital = JsonNode.Parse(CenarioDaBancaQueJulga.EditalComABanca())!.AsObject();
        alterar(edital["cronogramaFases"]!["fases"]!.AsArray().SelectMany(static fase => fase!["bancasRequeridas"]?.AsArray() ?? [])
            .Single(static banca => banca!["id"]!.GetValue<string>() == CenarioDaBancaQueJulga.BancaId.ToString())!);
        return PerfilCanonicoV1.Instancia.Serializar(edital);
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>Na banca que vota, o parecer que vale é o parecer final da votação, sobre o cadastro inteiro.</summary>
public sealed class ParecerDaVotacaoNoCadastroAbertoTests
{
    private const string Fundamentacao = "Fundamentação fictícia.";
    private static readonly DateTimeOffset Instante = new(2027, 2, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Motivo = Guid.CreateVersion7();
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact]
    public async Task Abrir_ParecerDeVotacao_TrazMotivoFundamentacaoEItensDoEditalSemDecisaoPorDocumento()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        CadastroRecebido cadastro = ParecerVigenteNoCadastroAbertoTests.Receber(cenario);
        ParecerDaBanca parecer = Registrar(cenario, cadastro.Avaliacao);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        ParecerVigenteDto vigente = aberto.ParecerVigente!;
        (aberto.Situacao, vigente.ParecerId, vigente.Numero, vigente.Resultado).Should().Be(("CONCLUIDA", parecer.Id, 1, "DEFERIDA"));
        (vigente.MotivoId, vigente.Fundamentacao).Should().Be((Motivo, Fundamentacao));
        vigente.ItensDoEdital.Should().Equal("9.14");
        vigente.Itens.Should().BeEmpty();
        vigente.Marcacoes.Should().BeEmpty();
        JsonSerializer.Serialize(vigente, JsonSerializerOptions.Web).Should()
            .NotContain("motivoFavoravelId").And.NotContain("textoDoAceite");
    }

    [Fact]
    public async Task Abrir_ParecerDeVotacaoSemItensDoEdital_TrazAListaVazia()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        CadastroRecebido cadastro = ParecerVigenteNoCadastroAbertoTests.Receber(cenario);
        Registrar(cenario, cadastro.Avaliacao, itensDoEdital: []);

        ParecerVigenteDto vigente = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.ParecerVigente!;

        JsonSerializer.Serialize(vigente, JsonSerializerOptions.Web).Should().Contain("\"itensDoEdital\":[]");
    }

    // O parecer final não tem atribuição, como a avaliação da banca que vota: nulo com nulo não é a mesma atribuição.
    [Fact]
    public async Task Abrir_ParecerDeVotacao_NaoRespondeOsItensDeConferencia()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        CadastroRecebido cadastro = ParecerVigenteNoCadastroAbertoTests.Receber(cenario);
        ParecerDaBanca parecer = Registrar(cenario, cadastro.Avaliacao);
        cenario.Cifrador.DecifrarAsync(parecer, Arg.Any<CancellationToken>()).Returns(new ParecerEmClaro(
            new(parecer.Id, true, Motivo, Fundamentacao), [],
            new(parecer.Id, null, [new(ParecerVigenteNoCadastroAbertoTests.ItemVisivel, RespostaDaConferencia.Atendido)])));

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ItensDeConferencia.Should().ContainSingle().Which.Resposta.Should().BeNull();
        aberto.ParecerVigente!.Marcacoes.Should().BeEmpty();
    }

    [Fact]
    public async Task Abrir_ParecerDoAtoIndividual_NaoTrazOsCamposDaVotacao()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = ParecerVigenteNoCadastroAbertoTests.Receber(cenario);
        ParecerVigenteNoCadastroAbertoTests.Registrar(cenario, cadastro.Avaliacao);

        ParecerVigenteDto vigente = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.ParecerVigente!;

        (vigente.MotivoId, vigente.Fundamentacao, vigente.ItensDoEdital).Should().Be((null, null, null));
        // Só os campos do próprio parecer: a decisão de um documento tem motivo e itens do edital com os mesmos nomes.
        JsonSerializer.SerializeToElement(vigente, JsonSerializerOptions.Web).EnumerateObject().Select(static campo => campo.Name)
            .Should().NotContain(["motivoId", "fundamentacao", "itensDoEdital"]);
    }

    [Fact]
    public async Task Abrir_SemPermissaoDeConsultarAAvaliacao_NaoDecifraOParecerDaVotacao()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(PermissaoSelecao.AvaliacoesAvaliar);
        CadastroRecebido cadastro = ParecerVigenteNoCadastroAbertoTests.Receber(cenario);
        Registrar(cenario, cadastro.Avaliacao);

        (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).IsFailure.Should().BeTrue();

        await cenario.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default(ParecerDaBanca)!, default);
    }

    private static CenarioDaConsultaDosCadastros Cenario(params PermissaoSelecao[] permissoes) => new(
        BancaQueAvaliaCadastrosDeTeste.Criar(tipo: TipoDeBanca.AnaliseDocumental, modo: ModoDeDeliberacao.ColegiadaComVotacao), permissoes);

    private static ParecerDaBanca Registrar(
        CenarioDaConsultaDosCadastros cenario, AvaliacaoDaConvocacao avaliacao, IReadOnlyList<string>? itensDoEdital = null)
    {
        VotacaoDaAvaliacao votacao = VotacaoDaAvaliacao.Criar(avaliacao.Id, 1,
            new(new ApuracaoDaVotacao(SentidoDoMotivo.Favoravel, 3, 0), FormaDoResultado.Unanimidade), [], null, Instante);
        ParecerFinalPreparado preparado = Preparar(itensDoEdital ?? ["9.14"]);
        ParecerDaBanca parecer = avaliacao.ConcluirPelaVotacao(
            votacao, cenario.Designacao!, preparado, [Guid.CreateVersion7()], null, Instante);
        cenario.Avaliacoes.ObterParecerAsync(parecer.Id, Arg.Any<CancellationToken>()).Returns(parecer);
        cenario.Cifrador.DecifrarAsync(parecer, Arg.Any<CancellationToken>()).Returns(preparado.EmClaro);
        return parecer;
    }

    private static ParecerFinalPreparado Preparar(IReadOnlyList<string> itensDoEdital)
    {
        Guid id = Guid.CreateVersion7();
        return new(
            new(new(id, true, Motivo, Fundamentacao) { ItensDoEdital = itensDoEdital }, [], new(id, null, [])),
            new(id, ConteudoCifradoDoParecer.Reidratar([1]), [], ConteudoCifradoDasMarcacoes.Reidratar([2])));
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

using static CenarioDaManifestacaoDoCandidato;

public sealed class ManifestarInteresseCommandHandlerTests
{
    private const string IndiceDaConfirmacao = "ux_manifestacoes_de_interesse_inscricao_chamada";

    [Fact(DisplayName = "Com o prazo aberto, grava a confirmação com o prazo usado e devolve o comprovante")]
    public async Task Confirmar_PrazoAberto_GravaEDevolveComprovante()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        PrazoDaManifestacaoDeInteresse prazo = cenario.ComPrazo(1, -1, 5);

        Result<ComprovanteDaManifestacaoDto> resultado = await cenario.ConfirmarAsync();

        ManifestacaoDeInteresseRecebida gravada = Gravada(cenario);
        (gravada.PrazoId, gravada.InscricaoId, gravada.ConfirmadaPor, gravada.ConfirmadaEm)
            .Should().Be((prazo.Id, cenario.Inscricao.Id, Conta, Agora));
        resultado.Value.Should().Be(new ComprovanteDaManifestacaoDto(gravada.Id, "000001", cenario.ProcessoId, NomeDoProcesso, 1,
            new CursoDaManifestacaoDto(cenario.OfertaId, cenario.NomeDaOferta), Agora));
        await cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O instante gravado tem a precisão do banco, em microssegundos")]
    public async Task Confirmar_InstanteEmMicrossegundos()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -1, 5);
        cenario.Relogio.GetUtcNow().Returns(Agora.AddTicks(7));

        (await cenario.ConfirmarAsync()).Value!.ConfirmadaEm.Should().Be(Agora);

        cenario.Relogio.Received(1).GetUtcNow();
    }

    [Theory(DisplayName = "O início e o fim fazem parte do prazo")]
    [InlineData(0, 5)]
    [InlineData(-5, 0)]
    public async Task Confirmar_NasBordasDoPrazo_Aceita(int inicio, int fim)
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, inicio, fim);

        (await cenario.ConfirmarAsync()).IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "Quem já confirmou recebe o mesmo comprovante, com o prazo aberto ou encerrado, sem gravar de novo")]
    [InlineData(5)]
    [InlineData(-1)]
    public async Task Confirmar_JaConfirmada_DevolveAExistente(int fim)
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        ManifestacaoDeInteresseRecebida existente = cenario.JaConfirmada(cenario.ComPrazo(1, -10, fim));

        ComprovanteDaManifestacaoDto comprovante = (await cenario.ConfirmarAsync()).Value!;

        (comprovante.ConfirmacaoId, comprovante.ConfirmadaEm).Should().Be((existente.Id, existente.ConfirmadaEm));
        await cenario.NadaFoiGravadoAsync();
    }

    [Theory(DisplayName = "Fora do prazo, a confirmação é recusada com o motivo")]
    [InlineData(1, 5, ManifestacaoDeInteresseErrorCodes.PrazoAindaNaoAberto)]
    [InlineData(-5, -1, ManifestacaoDeInteresseErrorCodes.PrazoEncerrado)]
    public async Task Confirmar_ForaDoPrazo_Recusa(int inicio, int fim, string codigo)
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, inicio, fim);

        (await cenario.ConfirmarAsync()).Error!.Code.Should().Be(codigo);

        await cenario.NadaFoiGravadoAsync();
    }

    [Theory(DisplayName = "Sem prazo, a recusa diz se o processo não prevê a manifestação ou se falta definir o prazo")]
    [InlineData(null, ManifestacaoDeInteresseErrorCodes.NaoPrevista)]
    [InlineData(ManifestacaoDeInteresse.UmaVez, ManifestacaoDeInteresseErrorCodes.PrazoNaoDefinido)]
    public async Task Confirmar_SemPrazo_Recusa(ManifestacaoDeInteresse? declaracao, string codigo)
    {
        CenarioDaManifestacaoDoCandidato cenario = new(declaracao);

        (await cenario.ConfirmarAsync()).Error!.Code.Should().Be(codigo);

        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "A retificação que retira a manifestação não derruba o prazo já registrado")]
    public async Task Confirmar_DeclaracaoRetirada_ValeOPrazo()
    {
        CenarioDaManifestacaoDoCandidato cenario = new(declaracao: null);
        cenario.ComPrazo(1, -1, 5);

        (await cenario.ConfirmarAsync()).IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "O número da chamada ausente ou menor que 1 é recusado no campo, sem ler prazo nem confirmação")]
    [InlineData(null)]
    [InlineData(0)]
    public async Task Confirmar_ChamadaInvalida_Recusa(int? chamada)
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -1, 5);

        Result<ComprovanteDaManifestacaoDto> resultado = await cenario.ConfirmarAsync(chamada);

        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("numeroDaChamada", CadastroDeReservaErrorCodes.NumeroDaChamadaInvalido));
        cenario.Confirmacoes.ReceivedCalls().Should().BeEmpty();
        await cenario.Prazos.DidNotReceiveWithAnyArgs().ObterVigenteAsync(default, default!, default);
    }

    [Fact(DisplayName = "Com a 1ª chamada confirmada, o pedido na 2ª grava a 2ª")]
    public async Task Confirmar_SegundaChamada_GravaASegunda()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.JaConfirmada(cenario.ComPrazo(1, -10, 5));
        PrazoDaManifestacaoDeInteresse segundo = cenario.ComPrazo(2, -1, 8);

        (await cenario.ConfirmarAsync(2)).Value!.NumeroDaChamada.Should().Be(2);

        Gravada(cenario).PrazoId.Should().Be(segundo.Id);
    }

    [Fact(DisplayName = "Repetir o pedido na 1ª com a 2ª aberta devolve o comprovante da 1ª, sem gravar a 2ª")]
    public async Task Confirmar_RepetidoComOutraAberta_NaoGravaAOutra()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        ManifestacaoDeInteresseRecebida daPrimeira = cenario.JaConfirmada(cenario.ComPrazo(1, -10, 5));
        cenario.ComPrazo(2, -1, 8);

        (await cenario.ConfirmarAsync()).Value!.ConfirmacaoId.Should().Be(daPrimeira.Id);

        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "O pedido na 1ª encerrada e não confirmada é recusado, mesmo com a 2ª aberta")]
    public async Task Confirmar_EncerradaComOutraAberta_Recusa()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -10, -5);
        cenario.ComPrazo(2, -1, 8);

        (await cenario.ConfirmarAsync()).Error!.Code.Should().Be(ManifestacaoDeInteresseErrorCodes.PrazoEncerrado);

        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "A chamada sem prazo é recusada, mesmo que outra tenha prazo aberto")]
    public async Task Confirmar_ChamadaSemPrazo_Recusa()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -1, 5);

        (await cenario.ConfirmarAsync(2)).Error!.Code.Should().Be(ManifestacaoDeInteresseErrorCodes.PrazoNaoDefinido);

        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "O rascunho responde como a inscrição que não existe, sem ler o prazo")]
    public async Task Confirmar_Rascunho_NaoEncontrada()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.Inscrever(SituacaoInscricao.Rascunho);

        (await cenario.ConfirmarAsync()).Error.Should().Be(Inscricao.NaoEncontrada);

        cenario.Prazos.ReceivedCalls().Should().BeEmpty();
        cenario.Confirmacoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem não tem inscrição ativa recebe a mesma recusa")]
    public async Task Confirmar_SemInscricaoAtiva_NaoEncontrada()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.SemInscricaoAtiva();

        (await cenario.ConfirmarAsync()).Error.Should().Be(Inscricao.NaoEncontrada);
    }

    [Fact(DisplayName = "A inscrição do mesmo CPF em outra conta é recusada")]
    public async Task Confirmar_OutraConta_Recusa()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -1, 5);
        cenario.Inscrever(SituacaoInscricao.Enviada, conta: "conta-de-outra-pessoa");

        (await cenario.ConfirmarAsync()).Error!.Code.Should().Be(InscricaoErrorCodes.DonoDivergente);

        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "O pedido que perde para outro simultâneo descarta as alterações e devolve a confirmação gravada")]
    public async Task Confirmar_Simultaneo_DevolveAVencedora()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        PrazoDaManifestacaoDeInteresse prazo = cenario.ComPrazo(1, -1, 5);
        ManifestacaoDeInteresseRecebida vencedora = cenario.Confirmacao(prazo);
        cenario.Confirmacoes.ObterAsync(cenario.Inscricao.Id, prazo.NumeroDaChamada, Arg.Any<CancellationToken>()).Returns(null, vencedora);
        FalharAoSalvar(cenario, IndiceDaConfirmacao);

        (await cenario.ConfirmarAsync()).Value!.ConfirmacaoId.Should().Be(vencedora.Id);

        cenario.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "O pedido repetido que passa do fim devolve a confirmação que o primeiro gravou nesse intervalo")]
    public async Task Confirmar_RepetidoNoFimDoPrazo_DevolveAGravada()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        PrazoDaManifestacaoDeInteresse prazo = cenario.ComPrazo(1, -5, -1);
        ManifestacaoDeInteresseRecebida gravada = cenario.Confirmacao(prazo);
        cenario.Confirmacoes.ObterAsync(cenario.Inscricao.Id, prazo.NumeroDaChamada, Arg.Any<CancellationToken>()).Returns(null, gravada);

        (await cenario.ConfirmarAsync()).Value!.ConfirmacaoId.Should().Be(gravada.Id);

        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "Se a confirmação que venceu não puder ser relida, a resposta é o conflito")]
    public async Task Confirmar_SimultaneoSemVencedora_Conflito()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -1, 5);
        FalharAoSalvar(cenario, IndiceDaConfirmacao);

        (await cenario.ConfirmarAsync()).Error!.Code.Should().Be("uniplus.concorrencia.conflito");
    }

    [Fact(DisplayName = "A falha de gravação que não é confirmação repetida não vira recusa")]
    public async Task Confirmar_OutraFalhaAoSalvar_Propaga()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -1, 5);
        FalharAoSalvar(cenario, "outro_indice");

        await FluentActions.Awaiting(() => cenario.ConfirmarAsync()).Should().ThrowAsync<DbUpdateException>();
    }

    private static void FalharAoSalvar(CenarioDaManifestacaoDoCandidato cenario, string indice) =>
        cenario.UnitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(ExcecaoDeBancoDeTeste.ViolacaoDeUnicidade(indice));

    private static ManifestacaoDeInteresseRecebida Gravada(CenarioDaManifestacaoDoCandidato cenario) =>
        (ManifestacaoDeInteresseRecebida)cenario.Confirmacoes.ReceivedCalls()
            .Single(static chamada => chamada.GetMethodInfo().Name == "Adicionar").GetArguments()[0]!;
}

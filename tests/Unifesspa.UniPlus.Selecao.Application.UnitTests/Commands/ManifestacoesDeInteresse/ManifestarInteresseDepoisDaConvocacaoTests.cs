namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

public sealed class ManifestarInteresseDepoisDaConvocacaoTests
{
    [Fact(DisplayName = "Com a confirmação pedida uma só vez, quem já foi convocado é recusado e nada é gravado")]
    public async Task Confirmar_UmaVezConvocada_Recusa()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -1, 5);
        cenario.Convocada();

        (await cenario.ConfirmarAsync()).Error!.Code.Should().Be(ManifestacaoDeInteresseErrorCodes.InscricaoJaConvocada);

        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "Com a confirmação pedida a cada chamada, quem já foi convocado confirma")]
    public async Task Confirmar_ACadaChamadaConvocada_Aceita()
    {
        CenarioDaManifestacaoDoCandidato cenario = new(ManifestacaoDeInteresse.ConfirmaACadaChamada);
        cenario.ComPrazo(2, -1, 5);
        cenario.Convocada();

        (await cenario.ConfirmarAsync(2)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Quem confirmou e foi convocado depois continua recebendo o comprovante")]
    public async Task Confirmar_ConvocadaDepois_DevolveOComprovante()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        ManifestacaoDeInteresseRecebida existente = cenario.JaConfirmada(cenario.ComPrazo(1, -10, -1));
        cenario.Convocada();

        (await cenario.ConfirmarAsync()).Value!.ConfirmacaoId.Should().Be(existente.Id);

        await cenario.NadaFoiGravadoAsync();
    }

    [Theory(DisplayName = "Ao convocado com o prazo por abrir ou encerrado, a recusa é só a de convocado")]
    [InlineData(1, 5)]
    [InlineData(-5, -1)]
    public async Task Confirmar_ConvocadaForaDoPrazo_RecusaDeConvocado(int inicio, int fim)
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, inicio, fim);
        cenario.Convocada();

        (await cenario.ConfirmarAsync()).Errors.Select(static recusa => recusa.Error.Code)
            .Should().Equal(ManifestacaoDeInteresseErrorCodes.InscricaoJaConvocada);
    }

    [Theory(DisplayName = "A retificação não muda a regra do prazo já registrado: vale a declaração da versão dele")]
    [InlineData(ManifestacaoDeInteresse.UmaVez, ManifestacaoDeInteresse.ConfirmaACadaChamada, false)]
    [InlineData(ManifestacaoDeInteresse.ConfirmaACadaChamada, ManifestacaoDeInteresse.UmaVez, true)]
    public async Task Confirmar_DeclaracaoRetificada_ValeADoPrazo(
        ManifestacaoDeInteresse doPrazo, ManifestacaoDeInteresse vigente, bool aceita)
    {
        CenarioDaManifestacaoDoCandidato cenario = new(doPrazo);
        cenario.ComPrazo(1, -1, 5);
        cenario.Convocada();
        cenario.Retificar(vigente);

        (await cenario.ConfirmarAsync()).IsSuccess.Should().Be(aceita);
    }

    [Fact(DisplayName = "Cada prazo segue a declaração da própria versão: a convocação impede num e não no outro")]
    public async Task Convocada_PrazosDeVersoesDiferentes_CadaUmPelaSua()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -1, 5);
        cenario.Retificar(ManifestacaoDeInteresse.ConfirmaACadaChamada);
        cenario.ComPrazo(2, -1, 8);
        cenario.Convocada();

        (await cenario.ConsultarAsync()).Value!.Chamadas.Select(static chamada => chamada.Situacao).Should().Equal(
            Situacao(SituacaoDaChamadaDoCandidato.JaConvocada), Situacao(SituacaoDaChamadaDoCandidato.Aberto));
        (await cenario.ConfirmarAsync()).Error!.Code.Should().Be(ManifestacaoDeInteresseErrorCodes.InscricaoJaConvocada);
        (await cenario.ConfirmarAsync(2)).IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "A consulta do convocado diz que ele já foi convocado, qualquer que seja o prazo")]
    [InlineData(1, 5)]
    [InlineData(-1, 5)]
    [InlineData(-5, -1)]
    public async Task Consultar_Convocada_DizJaConvocada(int inicio, int fim)
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, inicio, fim);
        cenario.Convocada();

        (await cenario.ConsultarAsync()).Value!.Chamadas.Select(static chamada => chamada.Situacao)
            .Should().Equal(Situacao(SituacaoDaChamadaDoCandidato.JaConvocada));
    }

    [Fact(DisplayName = "Na consulta, a chamada confirmada continua confirmada depois da convocação")]
    public async Task Consultar_ConfirmadaEConvocada_DizConfirmada()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.JaConfirmada(cenario.ComPrazo(1, -10, -1));
        cenario.Convocada();

        (await cenario.ConsultarAsync()).Value!.Chamadas.Select(static chamada => chamada.Situacao)
            .Should().Equal(Situacao(SituacaoDaChamadaDoCandidato.Confirmada));
    }

    [Fact(DisplayName = "Sem convocação, a versão guardada no prazo nem é lida")]
    public async Task Confirmar_SemConvocacao_NaoLeAVersaoDoPrazo()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -1, 5);

        (await cenario.ConfirmarAsync()).IsSuccess.Should().BeTrue();

        await cenario.Processos.DidNotReceiveWithAnyArgs().ObterVersaoDoProcessoAsync(default, default, default);
    }

    private static CodigoComRotulo<SituacaoDaChamadaDoCandidato> Situacao(SituacaoDaChamadaDoCandidato situacao) =>
        CodigoComRotulo<SituacaoDaChamadaDoCandidato>.De(situacao);
}

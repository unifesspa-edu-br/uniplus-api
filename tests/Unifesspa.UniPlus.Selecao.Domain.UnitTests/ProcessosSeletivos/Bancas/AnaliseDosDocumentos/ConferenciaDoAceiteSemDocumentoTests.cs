namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using static AnaliseDeTeste;
using static ParecerDeTeste;

/// <summary>O documento obrigatório que não foi apresentado não pode ser aceito.</summary>
public sealed class ConferenciaDoAceiteSemDocumentoTests
{
    private static readonly Guid OutraEtapaId = Guid.Parse("01990000-0000-7000-8000-000000000029");

    [Fact(DisplayName = "O aceite do obrigatório não enviado é recusado com o identificador do documento; a recusa do documento é registrada")]
    public void ObrigatorioNaoEnviado_SoPodeSerNaoAceito()
    {
        DocumentoExigido documento = Documento();
        ItensDaAnalise analise = Analise([RegraDe(documento)], NaoEnviada(documento));
        ItemDaAnalise item = analise.ADecidir[0];

        FieldError recusa = ConferirDecisoes(analise, Aceito(item)).Errors.Should().ContainSingle().Subject;

        (recusa.Field, recusa.Error.Code).Should().Be(("itens[0].resultado", ParecerDaBancaErrorCodes.AceiteSemDocumento));
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("itens", $"{item.ItemId:D}"));
        Conferir(analise, new(null, null, [NaoAceito(item)], TudoAceito().Marcacoes)).Value!.Deferida.Should().BeFalse();
    }

    [Fact(DisplayName = "O obrigatório não enviado de que falta dado para saber se vale também não pode ser aceito")]
    public void ObrigatorioIndeterminadoNaoEnviado_Recusa()
    {
        DocumentoExigido documento = DocumentoIndeterminado();
        ItensDaAnalise analise = Analise([RegraDe(documento)], NaoEnviada(documento));

        Recusas(ConferirDecisoes(analise, Aceito(analise.ADecidir[0])))
            .Should().Equal(("itens[0].resultado", ParecerDaBancaErrorCodes.AceiteSemDocumento));
    }

    [Fact(DisplayName = "O documento apresentado por outra exigência pode ser aceito")]
    public void ApresentadoPorOutraExigencia_Aceita()
    {
        DocumentoExigido documento = Documento();
        ComprovacaoDoCadastro comOAproveitado = Comprovacao([RegraDe(documento)], [Enviada(documento)]);
        ItensDaAnalise analise = ItensDaAnalise.DaEtapa(EtapaDaBancaId, AvaliacaoId, [NaoEnviada(documento)], comOAproveitado);

        ConferirDecisoes(analise, Aceito(analise.ADecidir[0])).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O documento enviado em quantidade menor que a pedida ainda é decidido pela banca")]
    public void EnviadoEmParte_Aceita()
    {
        DocumentoExigido documento = Documento();
        ItensDaAnalise analise = Analise([RegraDe(documento, quantidade: 2)], Enviada(documento));

        ConferirDecisoes(analise, Aceito(analise.ADecidir[0])).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O facultativo não enviado que muda o resultado continua podendo ser aceito")]
    public void FacultativoNaoEnviado_Aceita()
    {
        DocumentoExigido documento = Documento(obrigatorio: false, "ELIMINA_DO_PROCESSO");
        ItensDaAnalise analise = Analise([RegraDe(documento)], NaoEnviada(documento));

        ConferirDecisoes(analise, Aceito(analise.ADecidir[0])).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O dispensado, o que não se aplica, o bloqueado e o de outra etapa, sem arquivo, não impedem o aceite do que foi enviado")]
    public void SemArquivoQueNaoPedeDecisao_NaoImpede()
    {
        DocumentoExigido enviado = Documento();
        DocumentoExigido dispensado = Documento();
        DocumentoExigido naoSeAplica = DocumentoQueNaoSeAplica();
        DocumentoExigido bloqueado = DocumentoIndeterminado();
        DocumentoExigido deOutraEtapa = DocumentoDaEtapa(OutraEtapaId);
        RegraDeComprovacao[] regras = [BastaUm(RegraDe(enviado), RegraDe(dispensado)), RegraDe(naoSeAplica), RegraDe(bloqueado), RegraDe(deOutraEtapa)];
        ExigenciaDoCadastro[] exigencias = [Enviada(enviado), Dispensada(dispensado), NaoEnviada(bloqueado), NaoEnviada(deOutraEtapa)];
        ItensDaAnalise analise = ItensDaAnalise.DaEtapa(EtapaDaBancaId, AvaliacaoId, exigencias, Comprovacao(regras, exigencias, bloqueado.Id));

        ConferirDecisoes(analise, Aceito(analise.ADecidir.Should().ContainSingle().Subject)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A recusa sai com as demais do parecer, depois das de cada decisão e antes das do aceite e da lista de conferência")]
    public void ComOutrasRecusas_SaemTodasNaOrdem()
    {
        DocumentoExigido naoEnviado = Documento();
        DocumentoExigido semDecisao = Documento();
        ItensDaAnalise analise = Analise([RegraDe(naoEnviado), RegraDe(semDecisao)], NaoEnviada(naoEnviado), Enviada(semDecisao));
        DecisaoInformada aceito = Aceito(ItemDe(analise, naoEnviado)) with { Texto = "Documento legível." };

        Recusas(Conferir(analise, new(IdDesconhecido, null, [aceito, aceito with { Texto = null }], []))).Should().Equal(
            ("itens[0]", ParecerDaBancaErrorCodes.ItemAceitoComFundamentacao),
            ("itens[1].itemId", ParecerDaBancaErrorCodes.ItemRepetido),
            ("itens", ParecerDaBancaErrorCodes.ItemSemDecisao),
            ("itens[0].resultado", ParecerDaBancaErrorCodes.AceiteSemDocumento),
            ("itens[1].resultado", ParecerDaBancaErrorCodes.AceiteSemDocumento),
            ("motivoFavoravelId", ParecerDaBancaErrorCodes.MotivoInvalido),
            ("marcacoes", ConferenciaDaBancaErrorCodes.ItemSemMarcacao),
            ("marcacoes", ConferenciaDaBancaErrorCodes.ItemSemMarcacao));
    }

    private static Result<ParecerConferido> ConferirDecisoes(ItensDaAnalise analise, params DecisaoInformada[] decisoes) =>
        Conferir(analise, TudoAceito() with { Itens = decisoes });
}

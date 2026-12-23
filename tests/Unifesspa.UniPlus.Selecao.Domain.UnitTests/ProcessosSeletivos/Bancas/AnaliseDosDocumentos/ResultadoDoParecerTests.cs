namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using static AnaliseDeTeste;
using static ParecerDeTeste;

/// <summary>Quando a recusa de um documento indefere o cadastro (UNI-REQ-0070, ADR-0179).</summary>
public sealed class ResultadoDoParecerTests
{
    private static readonly Guid OutraEtapaId = Guid.Parse("01990000-0000-7000-8000-000000000029");

    [Theory(DisplayName = "O documento recusado indefere conforme a consequência declarada; sem ela, conforme a obrigatoriedade")]
    [InlineData(true, null, false)]
    [InlineData(false, null, true)]
    [InlineData(true, "SEM_EFEITO_NO_RESULTADO", true)]
    [InlineData(false, "ELIMINA_DO_PROCESSO", false)]
    public void DocumentoRecusado(bool obrigatorio, string? consequencia, bool deferida)
    {
        DocumentoExigido documento = Documento(obrigatorio, consequencia);
        ItensDaAnalise analise = Analise([RegraDe(documento)], Enviada(documento));

        VerificarResultado(analise, deferida, NaoAceito(ItemDe(analise, documento)));
    }

    [Fact(DisplayName = "Com o RG aceito, a Carteira de Identidade Nacional recusada não indefere e guarda o motivo e o texto")]
    public void AlternativaRecusadaComOutraAceita_Defere()
    {
        DocumentoExigido rg = Documento();
        DocumentoExigido cin = Documento();
        ItensDaAnalise analise = Analise([BastaUm(RegraDe(rg), RegraDe(cin))], Enviada(rg), Enviada(cin));

        ParecerConferido parecer = VerificarResultado(analise, deferida: true, Aceito(ItemDe(analise, rg)), NaoAceito(ItemDe(analise, cin)));

        parecer.Itens[1].Should().BeEquivalentTo(new
        {
            Resultado = ResultadoDoItemDoParecer.NaoAceito,
            MotivoId = (Guid?)MotivoDesfavoravelId,
            Texto = "A declaração não está assinada.",
        });
    }

    [Fact(DisplayName = "Com a Carteira de Identidade Nacional recusada, o RG dispensado e não enviado não atende o grupo")]
    public void AlternativaRecusadaComOutraDispensada_Indefere()
    {
        DocumentoExigido rg = Documento();
        DocumentoExigido cin = Documento();
        ItensDaAnalise analise = Analise([BastaUm(RegraDe(rg), RegraDe(cin))], Dispensada(rg), Enviada(cin));

        VerificarResultado(analise, deferida: false, NaoAceito(ItemDe(analise, cin)));
    }

    [Fact(DisplayName = "O RG aceito de uma pessoa da família não atende a exigência de outra")]
    public void AlternativaAceitaDeOutraPessoaDaFamilia_Indefere()
    {
        DocumentoExigido rg = Documento();
        DocumentoExigido cin = Documento();
        ItensDaAnalise analise = Analise([BastaUmPorPessoaDaFamilia(RegraDe(rg), RegraDe(cin))],
            Enviada(rg, "pessoa-1"), Dispensada(cin, "pessoa-1"), Dispensada(rg, "pessoa-2"), Enviada(cin, "pessoa-2"));
        DecisaoInformada daPrimeira = Aceito(ItemDe(analise, rg, "pessoa-1"));
        ItemDaAnalise daSegunda = ItemDe(analise, cin, "pessoa-2");

        VerificarResultado(analise, deferida: false, daPrimeira, NaoAceito(daSegunda));
        VerificarResultado(analise, deferida: true, daPrimeira, Aceito(daSegunda));
    }

    [Theory(DisplayName = "Basta A ou o conjunto de B e C: recusar C só não indefere quando A é aceito")]
    [InlineData(true)]
    [InlineData(false)]
    public void GrupoDentroDeGrupo(bool aceitaA)
    {
        DocumentoExigido a = Documento();
        DocumentoExigido b = Documento();
        DocumentoExigido c = Documento();
        ItensDaAnalise analise = Analise([BastaUm(RegraDe(a), Todos(RegraDe(b), RegraDe(c)))], Enviada(a), Enviada(b), Enviada(c));
        ItemDaAnalise doA = ItemDe(analise, a);

        VerificarResultado(analise, deferida: aceitaA,
            aceitaA ? Aceito(doA) : NaoAceito(doA), Aceito(ItemDe(analise, b)), NaoAceito(ItemDe(analise, c)));
    }

    [Theory(DisplayName = "A alternativa analisada em outra etapa vale pelo envio")]
    [InlineData(true)]
    [InlineData(false)]
    public void AlternativaDeOutraEtapa(bool enviada)
    {
        DocumentoExigido daBanca = Documento();
        DocumentoExigido deOutraEtapa = DocumentoDaEtapa(OutraEtapaId);
        ItensDaAnalise analise = Analise([BastaUm(RegraDe(daBanca), RegraDe(deOutraEtapa))],
            Enviada(daBanca), enviada ? Enviada(deOutraEtapa) : Dispensada(deOutraEtapa));

        VerificarResultado(analise, deferida: enviada, NaoAceito(ItemDe(analise, daBanca)));
    }

    [Theory(DisplayName = "A alternativa de outra etapa de que falta dado para saber se vale só atende o grupo quando foi enviada na quantidade pedida")]
    [InlineData(true, 1, true)]
    [InlineData(true, 2, false)]
    [InlineData(false, 1, false)]
    public void AlternativaIndeterminadaDeOutraEtapa(bool enviada, int quantidade, bool deferida)
    {
        DocumentoExigido daBanca = Documento();
        DocumentoExigido deOutraEtapa = DocumentoIndeterminado(OutraEtapaId);
        ItensDaAnalise analise = Analise([BastaUm(RegraDe(daBanca), RegraDe(deOutraEtapa, quantidade: quantidade))],
            Enviada(daBanca), enviada ? Enviada(deOutraEtapa) : NaoEnviada(deOutraEtapa));

        VerificarResultado(analise, deferida, NaoAceito(ItemDe(analise, daBanca)));
    }

    [Theory(DisplayName = "A alternativa indeterminada de outra etapa só atende a pessoa da família que a enviou")]
    [InlineData("pessoa-1", true)]
    [InlineData("pessoa-2", false)]
    public void AlternativaIndeterminadaDeOutraEtapa_PorPessoaDaFamilia(string quemEnviou, bool deferida)
    {
        DocumentoExigido daBanca = Documento();
        DocumentoExigido deOutraEtapa = DocumentoIndeterminado(OutraEtapaId);
        ItensDaAnalise analise = Analise([BastaUmPorPessoaDaFamilia(RegraDe(daBanca), RegraDe(deOutraEtapa))],
            Enviada(daBanca, "pessoa-1"), Enviada(daBanca, "pessoa-2"), Enviada(deOutraEtapa, quemEnviou));

        VerificarResultado(analise, deferida,
            NaoAceito(ItemDe(analise, daBanca, "pessoa-1")), Aceito(ItemDe(analise, daBanca, "pessoa-2")));
    }

    [Fact(DisplayName = "A exigência que só tem documento de outra etapa não muda o resultado desta banca")]
    public void ExigenciaDeOutraEtapaNaoEnviada_NaoIndefere()
    {
        DocumentoExigido daBanca = Documento();
        DocumentoExigido deOutraEtapa = DocumentoDaEtapa(OutraEtapaId);
        ItensDaAnalise analise = Analise([RegraDe(daBanca), RegraDe(deOutraEtapa)], Enviada(daBanca), NaoEnviada(deOutraEtapa));

        VerificarResultado(analise, deferida: true, Aceito(ItemDe(analise, daBanca)));
    }

    [Theory(DisplayName = "A obrigatória de que falta dado para saber se vale segue a decisão da banca")]
    [InlineData(true)]
    [InlineData(false)]
    public void ObrigatoriaIndeterminada(bool aceita)
    {
        DocumentoExigido documento = DocumentoIndeterminado();
        ItensDaAnalise analise = Analise([RegraDe(documento)], NaoEnviada(documento));
        ItemDaAnalise item = ItemDe(analise, documento);

        VerificarResultado(analise, deferida: aceita, aceita ? Aceito(item) : NaoAceito(item));
    }

    [Theory(DisplayName = "Em grupo que exige duas alternativas, a de outra etapa que falta só indefere quando a desta banca é recusada")]
    [InlineData(true)]
    [InlineData(false)]
    public void DuasAlternativas_UmaDeOutraEtapaNaoEnviada(bool aceita)
    {
        DocumentoExigido daBanca = Documento();
        DocumentoExigido deOutraEtapa = DocumentoDaEtapa(OutraEtapaId);
        ItensDaAnalise analise = Analise([PeloMenosDuas(RegraDe(daBanca), RegraDe(deOutraEtapa))], Enviada(daBanca), NaoEnviada(deOutraEtapa));
        ItemDaAnalise item = ItemDe(analise, daBanca);

        VerificarResultado(analise, deferida: aceita, aceita ? Aceito(item) : NaoAceito(item));
    }

    [Fact(DisplayName = "Em grupo que exige duas alternativas, a que não se aplica não indefere quem teve a outra aceita")]
    public void DuasAlternativas_UmaNaoSeAplica_Defere()
    {
        DocumentoExigido aplicavel = Documento();
        ItensDaAnalise analise = Analise([PeloMenosDuas(RegraDe(aplicavel), RegraDe(DocumentoQueNaoSeAplica()))], Enviada(aplicavel));

        VerificarResultado(analise, deferida: true, Aceito(ItemDe(analise, aplicavel)));
    }

    [Fact(DisplayName = "Basta A ou o conjunto de B e C: com B aceito, a falta de C, que é de outra etapa, não indefere")]
    public void GrupoDentroDeGrupo_FaltaSoDeOutraEtapa_Defere()
    {
        DocumentoExigido a = Documento(obrigatorio: false);
        DocumentoExigido b = Documento();
        DocumentoExigido c = DocumentoDaEtapa(OutraEtapaId);
        ItensDaAnalise analise = Analise([BastaUm(RegraDe(a), Todos(RegraDe(b), RegraDe(c)))], NaoEnviada(a), Enviada(b), NaoEnviada(c));

        VerificarResultado(analise, deferida: true, Aceito(ItemDe(analise, b)));
    }

    [Fact(DisplayName = "Em grupo com item por pessoa da família, a falta de uma pessoa não indefere pelo documento aceito de outra")]
    public void GrupoComItemRepetido_FaltaDeOutraPessoa_Defere()
    {
        DocumentoExigido daBanca = Documento(obrigatorio: false);
        DocumentoExigido deOutraEtapa = DocumentoDaEtapa(OutraEtapaId);
        ItensDaAnalise analise = Analise([BastaUm(TodosPorPessoaDaFamilia(RegraDe(daBanca), RegraDe(deOutraEtapa)))],
            Enviada(daBanca, "pessoa-1"), Enviada(deOutraEtapa, "pessoa-1"), NaoEnviada(daBanca, "pessoa-2"), NaoEnviada(deOutraEtapa, "pessoa-2"));

        VerificarResultado(analise, deferida: true, Aceito(ItemDe(analise, daBanca, "pessoa-1")));
    }

    [Theory(DisplayName = "A exigência que aguarda dados de outra fase, sozinha, não indefere nem quando é recusada")]
    [InlineData(true)]
    [InlineData(false)]
    public void QueAguardaOutraFase_Sozinha_Defere(bool aceita)
    {
        DocumentoExigido documento = DocumentoIndeterminado();
        ItensDaAnalise analise = ComExigenciaDeOutraFase(documento, RegraDe(documento), Enviada(documento));
        ItemDaAnalise item = ItemDe(analise, documento);

        VerificarResultado(analise, deferida: true, aceita ? Aceito(item) : NaoAceito(item));
    }

    [Theory(DisplayName = "A alternativa que aguarda dados de outra fase atende o grupo quando é aceita")]
    [InlineData(true)]
    [InlineData(false)]
    public void AlternativaQueAguardaOutraFase_SegueADecisao(bool aceita)
    {
        DocumentoExigido queAguarda = DocumentoIndeterminado();
        DocumentoExigido outra = Documento();
        ItensDaAnalise analise = ComExigenciaDeOutraFase(queAguarda, BastaUm(RegraDe(queAguarda), RegraDe(outra)), Enviada(queAguarda), Enviada(outra));
        ItemDaAnalise item = ItemDe(analise, queAguarda);

        VerificarResultado(analise, deferida: aceita, aceita ? Aceito(item) : NaoAceito(item), NaoAceito(ItemDe(analise, outra)));
    }

    [Fact(DisplayName = "A alternativa que aguarda dados de outra fase e não foi enviada não atende o grupo")]
    public void AlternativaQueAguardaOutraFase_SemItem_Indefere()
    {
        DocumentoExigido queAguarda = DocumentoIndeterminado();
        DocumentoExigido outra = Documento();
        ItensDaAnalise analise = ComExigenciaDeOutraFase(queAguarda, BastaUm(RegraDe(queAguarda), RegraDe(outra)), NaoEnviada(queAguarda), Enviada(outra));

        VerificarResultado(analise, deferida: false, NaoAceito(ItemDe(analise, outra)));
    }

    [Fact(DisplayName = "Com a alternativa que aguarda dados de outra fase sem decisão e a outra recusada, o resultado fica indefinido")]
    public void AlternativaQueAguardaOutraFase_SemDecisao_ResultadoIndefinido()
    {
        DocumentoExigido queAguarda = DocumentoIndeterminado();
        DocumentoExigido outra = Documento();
        ItensDaAnalise analise = ComExigenciaDeOutraFase(queAguarda, BastaUm(RegraDe(queAguarda), RegraDe(outra)), Enviada(queAguarda), Enviada(outra));

        CalculoDoResultadoDasExigencias.Calcular(analise, [NaoAceito(ItemDe(analise, outra))]).Should().Be(ResultadoDasExigencias.Indefinido);
    }

    private static ItensDaAnalise ComExigenciaDeOutraFase(DocumentoExigido documento, RegraDeComprovacao regra, params ExigenciaDoCadastro[] exigencias) =>
        ItensDaAnalise.DaEtapa(EtapaDaBancaId, AvaliacaoId, exigencias, Comprovacao([regra], exigencias, documento.Id));

    /// <summary>Confere o resultado e que o motivo e o texto do aceite são obrigatórios no deferimento e recusados no indeferimento.</summary>
    private static ParecerConferido VerificarResultado(ItensDaAnalise analise, bool deferida, params DecisaoInformada[] decisoes)
    {
        ParecerInformado comAceite = TudoAceito() with { Itens = decisoes };
        ParecerInformado semAceite = comAceite with { MotivoFavoravelId = null, TextoDoAceite = null };
        string recusa = deferida ? CodigosDeValidacao.Obrigatorio : ParecerDaBancaErrorCodes.AceiteComExigenciaNaoAtendida;

        ParecerConferido parecer = Conferir(analise, deferida ? comAceite : semAceite).Value!;

        parecer.Deferida.Should().Be(deferida);
        Recusas(Conferir(analise, deferida ? semAceite : comAceite)).Should().Equal(("motivoFavoravelId", recusa), ("textoDoAceite", recusa));
        return parecer;
    }
}

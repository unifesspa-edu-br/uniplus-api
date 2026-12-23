namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using static ParecerDeTeste;

public sealed class ConferenciaDoAceiteTests
{
    [Fact]
    public void Conferir_TudoAceitoSemMotivoFavoravel_ExigeOMotivo() =>
        Recusas(Conferir(TudoAceito() with { MotivoFavoravelId = null }))
            .Should().Equal(("motivoFavoravelId", CodigosDeValidacao.Obrigatorio));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n")]
    public void Conferir_TudoAceitoSemTexto_ExigeOTexto(string? texto) =>
        Recusas(Conferir(TudoAceito() with { TextoDoAceite = texto })).Should().Equal(("textoDoAceite", CodigosDeValidacao.Obrigatorio));

    [Fact]
    public void Conferir_TudoAceitoComMotivoDesfavoravel_RecusaOMotivo() =>
        Recusas(Conferir(TudoAceito() with { MotivoFavoravelId = MotivoDesfavoravelId }))
            .Should().Equal(("motivoFavoravelId", ParecerDaBancaErrorCodes.MotivoInvalido));

    [Fact]
    public void Conferir_MotivoETextoDoAceiteComExigenciaNaoAtendida_RecusaOsDois() =>
        Recusas(Conferir(TudoAceito() with { Itens = [NaoAceito(Primeiro), Aceito(Segundo), Aceito(Terceiro)] })).Should().Equal(
            ("motivoFavoravelId", ParecerDaBancaErrorCodes.AceiteComExigenciaNaoAtendida),
            ("textoDoAceite", ParecerDaBancaErrorCodes.AceiteComExigenciaNaoAtendida));

    [Theory]
    [InlineData(2_000, true)]
    [InlineData(2_001, false)]
    public void Conferir_TextoDoAceite_AceitaAteDoisMilCaracteres(int comprimento, bool aceito) =>
        Conferir(TudoAceito() with { TextoDoAceite = new string('a', comprimento) }).IsSuccess.Should().Be(aceito);

    [Fact]
    public void Conferir_DocumentoSemDecisaoENenhumNaoAceito_NaoCobraOAceite() =>
        Recusas(Conferir(TudoAceito() with { MotivoFavoravelId = null, TextoDoAceite = null, Itens = [Aceito(Primeiro), Aceito(Segundo)] }))
            .Should().Equal(("itens", ParecerDaBancaErrorCodes.ItemSemDecisao));

    [Fact]
    public void Conferir_MesmoDocumentoComDecisoesDiferentes_NaoCobraNemProibeOAceite() =>
        Recusas(Conferir(TudoAceito() with { Itens = [.. TudoAceito().Itens, NaoAceito(Primeiro)] }))
            .Should().Equal(("itens[3].itemId", ParecerDaBancaErrorCodes.ItemRepetido));

    [Fact]
    public void Conferir_SemDecisaoSoSobreOQueNaoMudaOResultado_CobraOAceite()
    {
        DocumentoExigido obrigatorio = AnaliseDeTeste.Documento();
        DocumentoExigido facultativo = AnaliseDeTeste.Documento(obrigatorio: false);
        ItensDaAnalise analise = ComOsDois([AnaliseDeTeste.RegraDe(obrigatorio), AnaliseDeTeste.RegraDe(facultativo)], obrigatorio, facultativo);

        Recusas(SemAceite(analise, Aceito(analise.ADecidir[0]))).Should().Equal(
            ("itens", ParecerDaBancaErrorCodes.ItemSemDecisao),
            ("motivoFavoravelId", CodigosDeValidacao.Obrigatorio),
            ("textoDoAceite", CodigosDeValidacao.Obrigatorio));
    }

    [Fact]
    public void Conferir_AlternativaRecusadaEAOutraSemDecisao_NaoCobraNemProibeOAceite()
    {
        DocumentoExigido rg = AnaliseDeTeste.Documento();
        DocumentoExigido cin = AnaliseDeTeste.Documento();
        ItensDaAnalise analise = ComOsDois([AnaliseDeTeste.BastaUm(AnaliseDeTeste.RegraDe(rg), AnaliseDeTeste.RegraDe(cin))], rg, cin);
        DecisaoInformada recusada = NaoAceito(analise.ADecidir[0]);

        Recusas(SemAceite(analise, recusada)).Should().Equal(("itens", ParecerDaBancaErrorCodes.ItemSemDecisao));
        Recusas(Conferir(analise, TudoAceito() with { Itens = [recusada] })).Should().Equal(("itens", ParecerDaBancaErrorCodes.ItemSemDecisao));
    }

    [Fact]
    public void Conferir_ObrigatorioRecusadoEOutroSemDecisao_ProibeOAceite() =>
        Recusas(Conferir(TudoAceito() with { Itens = [NaoAceito(Primeiro), Aceito(Segundo)] })).Should().Equal(
            ("itens", ParecerDaBancaErrorCodes.ItemSemDecisao),
            ("motivoFavoravelId", ParecerDaBancaErrorCodes.AceiteComExigenciaNaoAtendida),
            ("textoDoAceite", ParecerDaBancaErrorCodes.AceiteComExigenciaNaoAtendida));

    private static ItensDaAnalise ComOsDois(RegraDeComprovacao[] regras, DocumentoExigido primeiro, DocumentoExigido segundo) =>
        AnaliseDeTeste.Analise(regras, AnaliseDeTeste.Enviada(primeiro), AnaliseDeTeste.Enviada(segundo));

    private static Result<ParecerConferido> SemAceite(ItensDaAnalise analise, params DecisaoInformada[] decisoes) =>
        Conferir(analise, TudoAceito() with { MotivoFavoravelId = null, TextoDoAceite = null, Itens = decisoes });
}

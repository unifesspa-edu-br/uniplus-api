namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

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
    public void Conferir_MotivoETextoDoAceiteComItemNaoAceito_RecusaOsDois() =>
        Recusas(Conferir(TudoAceito() with { Itens = [NaoAceito(Primeiro), Aceito(Segundo), Aceito(Terceiro)] })).Should().Equal(
            ("motivoFavoravelId", ParecerDaBancaErrorCodes.AceiteComItemNaoAceito),
            ("textoDoAceite", ParecerDaBancaErrorCodes.AceiteComItemNaoAceito));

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
}

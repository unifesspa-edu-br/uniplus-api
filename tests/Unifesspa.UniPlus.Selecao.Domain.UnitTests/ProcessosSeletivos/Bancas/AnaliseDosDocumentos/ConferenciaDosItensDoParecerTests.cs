namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using static ParecerDeTeste;

public sealed class ConferenciaDosItensDoParecerTests
{
    [Fact]
    public void Conferir_DecisaoSemDocumento_ExigeODocumento() =>
        Recusas(Conferir(TudoAceito() with { Itens = [Aceito(Primeiro), Aceito(Segundo), Aceito(Terceiro), new(null, "ACEITO", null, null, null, null, null)] }))
            .Should().Equal(("itens[3].itemId", CodigosDeValidacao.Obrigatorio));

    [Fact]
    public void Conferir_DocumentoForaDoCadastro_RecusaCadaDecisaoSemContarRepeticao()
    {
        DecisaoInformada desconhecida = new(IdDesconhecido, "ACEITO", null, null, null, null, null);

        Recusas(Conferir(TudoAceito() with { Itens = [.. TudoAceito().Itens, desconhecida, desconhecida] })).Should().Equal(
            ("itens[3].itemId", ParecerDaBancaErrorCodes.ItemDesconhecido),
            ("itens[4].itemId", ParecerDaBancaErrorCodes.ItemDesconhecido));
    }

    [Fact]
    public void Conferir_DocumentoDecididoDuasVezes_RecusaASegundaDecisao() =>
        Recusas(Conferir(TudoAceito() with { Itens = [.. TudoAceito().Itens, Aceito(Primeiro)] }))
            .Should().Equal(("itens[3].itemId", ParecerDaBancaErrorCodes.ItemRepetido));

    [Theory]
    [InlineData(null, CodigosDeValidacao.Obrigatorio)]
    [InlineData(" ", CodigosDeValidacao.Obrigatorio)]
    [InlineData("aceito", ParecerDaBancaErrorCodes.ResultadoInvalido)]
    public void Conferir_ResultadoAusenteOuDesconhecido_Recusa(string? resultado, string codigo) =>
        Recusas(Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { Resultado = resultado })))
            .Should().Equal(("itens[0].resultado", codigo));

    [Fact]
    public void Conferir_ItemNaoAceitoSemMotivoESemTexto_ExigeOsDois() =>
        Recusas(Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { MotivoId = null, Texto = " \n" }))).Should().Equal(
            ("itens[0].motivoId", CodigosDeValidacao.Obrigatorio),
            ("itens[0].texto", CodigosDeValidacao.Obrigatorio));

    [Theory]
    [InlineData("01990000-0000-7000-8000-000000000005")]
    [InlineData("01990000-0000-7000-8000-000000000003")]
    public void Conferir_MotivoForaDaBancaOuFavoravel_RecusaNoItemNaoAceito(string motivoId) =>
        Recusas(Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { MotivoId = Guid.Parse(motivoId) })))
            .Should().Equal(("itens[0].motivoId", ParecerDaBancaErrorCodes.MotivoInvalido));

    [Fact]
    public void Conferir_ItemAceitoComMotivoTextoOuItemDoEdital_RecusaCadaUm()
    {
        DecisaoInformada[] decisoes =
        [
            Aceito(Primeiro) with { MotivoId = MotivoDesfavoravelId },
            Aceito(Segundo) with { Texto = "Documento legível." },
            Aceito(Terceiro) with { ItensDoEdital = ["9.14"] },
        ];

        Recusas(Conferir(TudoAceito() with { Itens = decisoes })).Should().Equal(
            ("itens[0]", ParecerDaBancaErrorCodes.ItemAceitoComFundamentacao),
            ("itens[1]", ParecerDaBancaErrorCodes.ItemAceitoComFundamentacao),
            ("itens[2]", ParecerDaBancaErrorCodes.ItemAceitoComFundamentacao));
    }

    [Theory]
    [InlineData(2_000, true)]
    [InlineData(2_001, false)]
    public void Conferir_TextoDoItem_AceitaAteDoisMilCaracteres(int comprimento, bool aceito) =>
        Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { Texto = new string('a', comprimento) })).IsSuccess.Should().Be(aceito);

    [Fact]
    public void Conferir_TextoLongoComCaractereDeControle_DevolveAsDuasRecusas() =>
        Recusas(Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { Texto = $"{new string('a', 2_000)}\0a" }))).Should().Equal(
            ("itens[0].texto", CodigosDeValidacao.Tamanho),
            ("itens[0].texto", CodigosDeValidacao.Formato));

    // U+0085 e U+000C são controles que o .NET também trata como espaço, e aparar o texto os tiraria.
    [Theory]
    [InlineData("\u0085Falta a assinatura.")]
    [InlineData("Falta a assinatura.\u000C")]
    [InlineData("\u0085")]
    public void Conferir_CaractereDeControleNaPontaDoTexto_Recusa(string texto) =>
        Recusas(Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { Texto = texto })))
            .Should().Contain(("itens[0].texto", CodigosDeValidacao.Formato));

    [Fact]
    public void Conferir_TextoComQuebraDeLinhaETabulacao_Aceita() =>
        Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { Texto = "Falta:\r\n\ta assinatura." })).IsSuccess.Should().BeTrue();

    [Fact]
    public void Conferir_ItensDoEditalVazios_Aceita() =>
        Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { ItensDoEdital = [] })).IsSuccess.Should().BeTrue();

    [Fact]
    public void Conferir_ItensDoEditalComDefeito_RecusaCadaPosicao()
    {
        string?[] itensDoEdital = ["9.14", new string('9', 20), new string('9', 21), " 9.14 ", " ", "9\u0007", "9.1 a)", "9.1 A)"];

        Recusas(Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { ItensDoEdital = itensDoEdital }))).Should().Equal(
            ("itens[0].itensDoEdital[2]", CodigosDeValidacao.Tamanho),
            ("itens[0].itensDoEdital[3]", ParecerDaBancaErrorCodes.ItemDoEditalRepetido),
            ("itens[0].itensDoEdital[4]", CodigosDeValidacao.Obrigatorio),
            ("itens[0].itensDoEdital[5]", CodigosDeValidacao.Formato),
            ("itens[0].itensDoEdital[7]", ParecerDaBancaErrorCodes.ItemDoEditalRepetido));
    }

    [Theory]
    [InlineData(21)]
    [InlineData(1_000)]
    public void Conferir_ItensDoEdital_NaoTemLimiteDeQuantidadeEGuardaAOrdem(int quantidade)
    {
        DecisaoInformada decisao = ComItensDoEdital(quantidade);

        ParecerConferido conferido = Conferir(ComPrimeiroNaoAceito(decisao)).Value!;

        conferido.Itens.Single(item => item.Item.ItemId == Primeiro.ItemId).ItensDoEdital.Should().Equal(decisao.ItensDoEdital);
    }

    [Fact]
    public void Conferir_DocumentosSemDecisao_RecusaCadaUmComOIdentificador()
    {
        Result<ParecerConferido> resultado = Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro)) with { Itens = [NaoAceito(Primeiro)] });

        Recusas(resultado).Should().Equal(("itens", ParecerDaBancaErrorCodes.ItemSemDecisao), ("itens", ParecerDaBancaErrorCodes.ItemSemDecisao));
        resultado.Errors.SelectMany(static recusa => recusa.Identificadores!).Should().Equal(
            new IdentificadorDoItem("itens", $"{Segundo.ItemId:D}"), new IdentificadorDoItem("itens", $"{Terceiro.ItemId:D}"));
    }

    [Fact]
    public void Conferir_DocumentoQueQuemAvaliaNaoPodeAbrir_RecusaComOIdentificador()
    {
        FieldError recusa = Conferir(TudoAceito(), Segundo.ItemId).Errors.Should().ContainSingle().Subject;

        (recusa.Field, recusa.Error.Code).Should().Be(("itens", ParecerDaBancaErrorCodes.ItemSemAcesso));
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("itens", $"{Segundo.ItemId:D}"));
    }

    private static DecisaoInformada ComItensDoEdital(int quantidade) =>
        NaoAceito(Primeiro) with { ItensDoEdital = [.. Enumerable.Range(1, quantidade).Select(static numero => $"9.{numero}")] };
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using static AnaliseDeTeste;
using static ParecerDeTeste;

public sealed class ConferenciaDasDatasDoItemTests
{
    private const string DataDeEmissao = "itens[0].dataDeEmissao";
    private const string DataDeVencimento = "itens[0].dataDeVencimento";

    public static TheoryData<bool, bool, string[]> DatasQueCadaExigenciaPede => new()
    {
        { false, false, [] },
        { true, false, [DataDeEmissao] },
        { false, true, [DataDeVencimento] },
        { true, true, [DataDeEmissao, DataDeVencimento] },
    };

    [Theory]
    [MemberData(nameof(DatasQueCadaExigenciaPede))]
    public void Conferir_AceitoSemData_ExigeSoAsQueAExigenciaPede(bool comPrazoDeEmissao, bool exigeValido, string[] campos)
    {
        ItensDaAnalise analise = ComUmDocumento(DocumentoComDatas(comPrazoDeEmissao, exigeValido));

        Recusas(ConferirAceite(analise, null, null)).Should().Equal(campos.Select(static campo => ((string?)campo, CodigosDeValidacao.Obrigatorio)));
    }

    [Theory]
    [InlineData(false, true, DataDeEmissao)]
    [InlineData(true, false, DataDeVencimento)]
    public void Conferir_DataQueAExigenciaNaoPede_RecusaSoEla(bool comPrazoDeEmissao, bool exigeValido, string campo)
    {
        ItensDaAnalise analise = ComUmDocumento(DocumentoComDatas(comPrazoDeEmissao, exigeValido));

        Recusas(ConferirAceite(analise, Emissao, Vencimento)).Should().Equal((campo, ParecerDaBancaErrorCodes.DataNaoExigida));
    }

    [Fact]
    public void Conferir_AceitoComAsDatas_GuardaAsDuas()
    {
        DecisaoConferida decisao = ConferirAceite(ComUmDocumento(DocumentoComDatas()), Emissao, Vencimento).Value!.Itens[0];

        (decisao.DataDeEmissao, decisao.DataDeVencimento).Should().Be((Emissao, Vencimento));
    }

    [Fact]
    public void Conferir_AceitoSemArquivo_NaoExigeAsDatas()
    {
        DocumentoExigido documento = DocumentoComDatas();

        Recusas(ConferirAceite(Analise([RegraDe(documento)], NaoEnviada(documento)), null, null))
            .Should().Equal(("itens[0].resultado", ParecerDaBancaErrorCodes.AceiteSemDocumento));
    }

    [Fact]
    public void Conferir_NaoAceito_GuardaADataInformadaENaoExigeAOutra()
    {
        ItensDaAnalise analise = ComUmDocumento(DocumentoComDatas());
        DecisaoInformada naoAceito = NaoAceito(analise.ADecidir[0]) with { DataDeEmissao = Emissao };

        DecisaoConferida decisao = Conferir(analise, new(null, null, [naoAceito], TudoAceito().Marcacoes)).Value!.Itens[0];

        (decisao.DataDeEmissao, decisao.DataDeVencimento).Should().Be((Emissao, null));
    }

    [Fact]
    public void Conferir_NaoAceitoComDataQueAExigenciaNaoPede_Recusa() =>
        Recusas(Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { DataDeEmissao = Emissao })))
            .Should().Equal((DataDeEmissao, ParecerDaBancaErrorCodes.DataNaoExigida));

    [Fact]
    public void Conferir_DataRecusada_TrazOIdentificadorDoDocumento()
    {
        ItensDaAnalise analise = ComUmDocumento(DocumentoComDatas(exigeValido: false));

        ConferirAceite(analise, null, null).Errors.Should().ContainSingle()
            .Which.Identificadores.Should().Equal(new IdentificadorDoItem("itens", $"{analise.ADecidir[0].ItemId:D}"));
    }

    private static ItensDaAnalise ComUmDocumento(DocumentoExigido documento) => Analise([RegraDe(documento)], Enviada(documento));

    private static Result<ParecerConferido> ConferirAceite(ItensDaAnalise analise, DateOnly? emissao, DateOnly? vencimento) =>
        Conferir(analise, TudoAceito() with
        {
            Itens = [Aceito(analise.ADecidir[0]) with { DataDeEmissao = emissao, DataDeVencimento = vencimento }],
        });
}

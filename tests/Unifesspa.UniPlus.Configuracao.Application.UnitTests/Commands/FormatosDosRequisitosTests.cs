namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Contracts;

public sealed class FormatosDosRequisitosTests
{
    [Fact]
    public void Ler_FormatosDoCatalogo_DeclaraOsCodigos()
    {
        string[] codigos = ["PDF", "JPEG", "PNG", "DOCX", "ODT", "XLSX", "ODS"];
        RequisitosLidosDoDocumento lidos = RequisitosLidosDoDocumento.Ler(new(FormatosPermitidos: codigos));

        lidos.Recusas.Should().BeEmpty();
        lidos.Declarados!.FormatosPermitidos.Should().Equal(codigos);
    }

    [Fact]
    public void Ler_ListaVazia_RecusaNaLista()
    {
        RequisitosLidosDoDocumento lidos = RequisitosLidosDoDocumento.Ler(new(FormatosPermitidos: []));

        lidos.Recusas.Should().ContainSingle().Which.Field.Should().Be("requisitos.formatosPermitidos");
        lidos.Declarados.Should().BeNull();
    }

    [Fact]
    public void Ler_FormatosInvalidosERepetidos_AcumulaRecusasSemExporTexto()
    {
        RequisitosLidosDoDocumento lidos = RequisitosLidosDoDocumento.Ler(new(FormatosPermitidos: ["PDF", "segredo", "PDF", "segredo"]));

        lidos.Recusas.Select(static recusa => recusa.Field).Should().Equal("requisitos.formatosPermitidos[1]", "requisitos.formatosPermitidos[2]", "requisitos.formatosPermitidos[3]", "requisitos.formatosPermitidos[3]");
        lidos.Recusas.Should().OnlyContain(static recusa => !recusa.Error.Message.Contains("segredo") && recusa.Error.Message.Contains("PDF —"));
    }

    [Fact]
    public void Ler_FormatosEPrazoInvalidos_AcumulaRecusas()
    {
        PrazoDeEmissaoDoModeloInput prazo = new("desconhecido", null, null, null, null);
        RequisitosLidosDoDocumento lidos = RequisitosLidosDoDocumento.Ler(new(prazo, null, ["invalido"]));

        lidos.Recusas.Select(static recusa => recusa.Field).Should().BeEquivalentTo("requisitos.prazoDeEmissao.escolha", "requisitos.formatosPermitidos[0]");
    }
}

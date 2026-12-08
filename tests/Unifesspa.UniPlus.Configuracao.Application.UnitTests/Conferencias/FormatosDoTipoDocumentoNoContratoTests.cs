namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Conferencias;

using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDocumento;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public sealed class FormatosDoTipoDocumentoNoContratoTests
{
    [Theory]
    [InlineData(typeof(CriarTipoDocumentoCommand))]
    [InlineData(typeof(AtualizarTipoDocumentoCommand))]
    [InlineData(typeof(TipoDocumentoDto))]
    [InlineData(typeof(DetalheDoTipoDeDocumentoDto))]
    public void FormatosAceitos_CampoDoContrato_DeclaraCodigosDoCatalogo(Type tipo)
    {
        ArgumentNullException.ThrowIfNull(tipo);
        JsonPropertyInfo propriedade = JsonSerializerOptions.Default.GetTypeInfo(tipo).Properties
            .Single(static propriedade => propriedade.Name == "FormatosAceitos");

        ((MemberInfo)propriedade.AttributeProvider!).CustomAttributes.Select(static atributo => atributo.AttributeType)
            .Should().Contain(typeof(AceitaCodigosDeAttribute<FormatoDoTipoDeDocumento>));
    }

    [Fact]
    public void FormatoDoTipoDeDocumento_Catalogo_PublicaOsSeteCodigos()
    {
        CatalogoDe<FormatoDoTipoDeDocumento>.Todos().Select(static formato => formato.Codigo)
            .Should().Equal("PDF", "JPEG", "PNG", "DOCX", "ODT", "XLSX", "ODS");
    }
}

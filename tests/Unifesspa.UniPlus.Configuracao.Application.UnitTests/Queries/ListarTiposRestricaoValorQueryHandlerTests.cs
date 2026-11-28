namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;

public sealed class ListarTiposRestricaoValorQueryHandlerTests
{
    private static readonly string[] TodosOsDeclaraveis =
        ["FAIXA_NUMERICA", "TAMANHO_TEXTO", "OPCOES_PERMITIDAS", "OPCOES_DAS_RESPOSTAS", "MUNICIPIOS_DA_UF", "FAIXA_DE_DATA"];

    [Theory(DisplayName = "Sem tipo de campo, ou com texto vazio, lista todos os tipos declaráveis na ordem do enum")]
    [InlineData(null)]
    [InlineData("")]
    public void Handle_SemFiltro_ListaTodosOsDeclaraveis(string? tipoDeCampo)
    {
        Result<IReadOnlyList<CodigoComRotulo<TipoRestricaoValor>>> resultado = ListarTiposRestricaoValorQueryHandler.Handle(new(tipoDeCampo));

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Select(static par => par.Codigo).Should().Equal(TodosOsDeclaraveis);
    }

    [Theory(DisplayName = "Com tipo de campo, lista só os tipos que cabem nele")]
    [InlineData("NUMERO", new[] { "FAIXA_NUMERICA" })]
    [InlineData("TEXTO", new[] { "TAMANHO_TEXTO" })]
    [InlineData("ESCOLHA_UNICA", new[] { "OPCOES_PERMITIDAS", "OPCOES_DAS_RESPOSTAS" })]
    [InlineData("ESCOLHA_MULTIPLA", new[] { "OPCOES_PERMITIDAS", "OPCOES_DAS_RESPOSTAS" })]
    [InlineData("MUNICIPIO", new[] { "MUNICIPIOS_DA_UF" })]
    [InlineData("DATA", new[] { "FAIXA_DE_DATA" })]
    [InlineData("SIM_OU_NAO", new string[0])]
    [InlineData("ENDERECO", new string[0])]
    public void Handle_ComTipoDeCampo_ListaOsQueCabem(string tipoDeCampo, string[] esperados)
    {
        Result<IReadOnlyList<CodigoComRotulo<TipoRestricaoValor>>> resultado = ListarTiposRestricaoValorQueryHandler.Handle(new(tipoDeCampo));

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Select(static par => par.Codigo).Should().Equal(esperados);
    }

    [Theory(DisplayName = "O rótulo vem do catálogo e o formato de texto nunca aparece")]
    [InlineData(null)]
    [InlineData("TEXTO")]
    public void Handle_Pares_VemDoCatalogoSemFormatoDeTexto(string? tipoDeCampo)
    {
        IReadOnlyList<CodigoComRotulo<TipoRestricaoValor>> itens = ListarTiposRestricaoValorQueryHandler.Handle(new(tipoDeCampo)).Value!;

        itens.Should().OnlyContain(par => par.Codigo != "FORMATO_TEXTO");
        itens.Should().OnlyContain(par => par.Equals(CodigoComRotulo<TipoRestricaoValor>.De(CatalogoDe<TipoRestricaoValor>.Obter(par.Codigo))));
    }

    [Theory(DisplayName = "Tipo de campo desconhecido, inclusive em minúsculo ou com espaços, é recusado")]
    [InlineData("INEXISTENTE")]
    [InlineData("numero")]
    [InlineData("  ")]
    [InlineData(" NUMERO")]
    public void Handle_TipoDeCampoDesconhecido_RecusaComOCodigoDoFiltro(string tipoDeCampo)
    {
        Result<IReadOnlyList<CodigoComRotulo<TipoRestricaoValor>>> resultado = ListarTiposRestricaoValorQueryHandler.Handle(new(tipoDeCampo));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(RestricaoValorErrorCodes.FiltroDeTipoDeCampoInvalido);
    }
}

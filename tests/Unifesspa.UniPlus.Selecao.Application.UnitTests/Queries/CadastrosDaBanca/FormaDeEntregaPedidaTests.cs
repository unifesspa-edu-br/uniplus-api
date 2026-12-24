namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;

public sealed class FormaDeEntregaPedidaTests
{
    [Theory(DisplayName = "Sem a forma no pedido, o arquivo é entregue para baixar")]
    [InlineData(null)]
    [InlineData("")]
    public void Ler_SemForma_ParaBaixar(string? vazia) =>
        FormaDeEntregaPedida.Ler(vazia).Value.Should().Be(FormaDeEntregaDoArquivo.ParaBaixar);

    [Theory(DisplayName = "Cada código publicado corresponde a uma forma de entrega")]
    [InlineData("PARA_BAIXAR", FormaDeEntregaDoArquivo.ParaBaixar)]
    [InlineData("PARA_VER", FormaDeEntregaDoArquivo.ParaVer)]
    public void Ler_CodigoPublicado_LeAForma(string codigo, FormaDeEntregaDoArquivo forma) =>
        FormaDeEntregaPedida.Ler(codigo).Value.Should().Be(forma);

    [Theory(DisplayName = "O código não publicado é recusado como valor inválido da requisição")]
    [InlineData("ParaVer")]
    [InlineData("para_ver")]
    [InlineData("1")]
    [InlineData(" ")]
    public void Ler_CodigoNaoPublicado_Recusa(string codigo) =>
        FormaDeEntregaPedida.Ler(codigo).Error!.Code.Should().Be(InvalidRequestErrorCodes.InvalidValue);
}

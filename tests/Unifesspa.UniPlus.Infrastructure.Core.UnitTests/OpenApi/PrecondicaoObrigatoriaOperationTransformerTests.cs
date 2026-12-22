namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.OpenApi;

using AwesomeAssertions;

using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Apoio;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Apoio.ControllersDeTeste;

public sealed class PrecondicaoObrigatoriaOperationTransformerTests
{
    private static readonly AcoesDoMvcDeTeste Mvc = new(typeof(PrecondicaoObrigatoriaDeTesteController));

    [Theory(DisplayName = "O If-Match vira obrigatório e a descrição diz o status com que a rota recusa a versão fraca")]
    [InlineData(nameof(PrecondicaoObrigatoriaDeTesteController.Padrao), "e produz 412.")]
    [InlineData(nameof(PrecondicaoObrigatoriaDeTesteController.ComFormatoRecusado), "e produz 400.")]
    public async Task IfMatch_DizOStatusDaVersaoFraca(string acao, string fim)
    {
        OpenApiParameter ifMatch = new() { Name = "If-Match", In = ParameterLocation.Header };
        OpenApiOperation operacao = new() { Parameters = [ifMatch] };
        OpenApiOperationTransformerContext contexto = new()
        {
            DocumentName = "configuracao",
            ApplicationServices = Substitute.For<IServiceProvider>(),
            Description = Mvc.Descricao(typeof(PrecondicaoObrigatoriaDeTesteController), acao, "PUT"),
        };

        await new PrecondicaoObrigatoriaOperationTransformer().TransformAsync(operacao, contexto, CancellationToken.None);

        ifMatch.Required.Should().BeTrue();
        ifMatch.Description.Should().EndWith(fim);
    }
}

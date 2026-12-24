namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Errors;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A resposta que cita um erro leva o mesmo código que a recusa por ele levaria.</summary>
public sealed class CodigoPublicoDoErroTests
{
    private static readonly DomainErrorMappingRegistry Catalogo = new([new KernelDomainErrorRegistration()],
        new ProblemTypeUriFactory(Options.Create(new ProblemTypeOptions { BaseUri = "https://unifesspa-edu-br.github.io/uniplus-developers/erros/" })));

    [Fact(DisplayName = "Todo código do domínio sai com o código público da recusa")]
    public void CodigoPublicoDe_ErroDoCatalogo_EOMesmoDaRecusa()
    {
        string[] codigos = [.. new KernelDomainErrorRegistration().GetMappings().Select(static par => par.Key)];

        codigos.Should().NotBeEmpty().And.AllSatisfy(static codigo => DomainErrorProblemDetailsFactory.CodigoPublicoDe(codigo, Catalogo)
            .Should().Be(DomainErrorProblemDetailsFactory.Resolve(new DomainError(codigo, "Erro."), Catalogo).Code));
    }

    [Fact(DisplayName = "O código que o catálogo não conhece sai como erro não mapeado")]
    public void CodigoPublicoDe_ErroForaDoCatalogo_NaoExpoeOCodigoDoDominio() =>
        DomainErrorProblemDetailsFactory.CodigoPublicoDe("Codigo.NaoMapeado", Catalogo)
            .Should().Be(ErrosDaFronteiraHttp.ErroDeDominioNaoMapeado.Code);
}

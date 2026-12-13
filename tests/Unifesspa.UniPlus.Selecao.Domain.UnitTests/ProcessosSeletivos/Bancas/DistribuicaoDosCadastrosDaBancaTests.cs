namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Xunit;

public sealed class DistribuicaoDosCadastrosDaBancaTests
{
    [Theory]
    [InlineData("AUTOMATICA", FormaDeAtribuicaoAosAvaliadores.Automatica)]
    [InlineData("MANUAL", FormaDeAtribuicaoAosAvaliadores.Manual)]
    [InlineData("ESCOLHA_DO_AVALIADOR", FormaDeAtribuicaoAosAvaliadores.EscolhaDoAvaliador)]
    public void Criar_ValoresValidos_ConservaDeclaracao(string codigo, FormaDeAtribuicaoAosAvaliadores esperada)
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(1, codigo);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.LimiteDeCadastrosPorAvaliador.Should().Be(1);
        resultado.Value.FormaDeAtribuicaoAosAvaliadores.Should().Be(esperada);
    }

    [Fact]
    public void Criar_CamposAusentes_AceitaAusencia()
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(null, null);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.LimiteDeCadastrosPorAvaliador.Should().BeNull();
        resultado.Value.FormaDeAtribuicaoAosAvaliadores.Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1.5)]
    [InlineData(2147483648)]
    public void Criar_LimiteInvalidoEFormaDesconhecida_AcumulaRecusas(double limite)
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar((decimal)limite, "DESCONHECIDA");
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido, "Informe um número de cadastros por avaliador maior que zero."),
            ("formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida, "Informe uma forma de atribuição conhecida."));
    }
}

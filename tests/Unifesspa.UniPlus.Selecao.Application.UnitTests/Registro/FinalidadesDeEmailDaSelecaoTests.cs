namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Registro;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Selecao.Application.Registro;

public sealed class FinalidadesDeEmailDaSelecaoTests
{
    [Fact(DisplayName = "A Seleção declara uma vez as finalidades dos avisos de sessão agendada e alterada")]
    public void AddSelecaoApplication_ChamadoDuasVezes_DeclaraAsFinalidadesUmaVez()
    {
        ServiceCollection servicos = new();
        servicos.AddSelecaoApplication();
        servicos.AddSelecaoApplication();
        using ServiceProvider provedor = servicos.BuildServiceProvider();

        IFinalidadesDeEmailDoModulo declaracao = provedor.GetServices<IFinalidadesDeEmailDoModulo>().Should().ContainSingle().Subject;

        declaracao.Modulo.Should().Be(ModuloEmissorDeEmailDaSelecao.Nome);
        declaracao.Finalidades.Should().Equal("selecao.sessao-agendada", "selecao.sessao-alterada");
    }
}

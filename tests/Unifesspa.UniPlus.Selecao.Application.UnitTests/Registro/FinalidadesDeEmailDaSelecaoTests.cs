namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Registro;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Selecao.Application.Registro;

public sealed class FinalidadesDeEmailDaSelecaoTests
{
    [Fact(DisplayName = "A Seleção declara uma vez as finalidades dos avisos de sessão, do código de confirmação, este com prazo curto, e da pré-análise")]
    public void AddSelecaoApplication_ChamadoDuasVezes_DeclaraAsFinalidadesUmaVez()
    {
        ServiceCollection servicos = new();
        servicos.AddSelecaoApplication();
        servicos.AddSelecaoApplication();
        using ServiceProvider provedor = servicos.BuildServiceProvider();

        IFinalidadesDeEmailDoModulo declaracao = provedor.GetServices<IFinalidadesDeEmailDoModulo>().Should().ContainSingle().Subject;

        declaracao.Modulo.Should().Be(ModuloEmissorDeEmailDaSelecao.Nome);
        declaracao.Finalidades.Should().Equal("selecao.sessao-agendada", "selecao.sessao-alterada", "selecao.codigo-de-confirmacao-do-email",
            "selecao.pre-analise-sem-conclusao");
        declaracao.PrazosCurtos.Should().ContainSingle()
            .Which.Should().Be(KeyValuePair.Create("selecao.codigo-de-confirmacao-do-email", TimeSpan.FromMinutes(15)));
    }
}

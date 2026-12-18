namespace Unifesspa.UniPlus.Contratos.UnitTests.SolutionRules;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Contratos.UnitTests.Hosting;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

public sealed class ErroDaContagemDoPrazoDeRecursoTests
{
    [Fact]
    public void CalendarioSemCobertura_Registrado_MapeiaPara422()
    {
        const string codigo = "uniplus.selecao.recurso.calendario_sem_cobertura";
        DomainErrorMapping mapeamento = HostsDoProdutoIniciados.Executaveis
            .SelectMany(executavel => HostsDoProdutoIniciados.Obter(executavel).ProvedorDeServicos.GetServices<IDomainErrorRegistration>())
            .SelectMany(registro => registro.GetMappings()).Last(par => par.Key == codigo).Value;
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, mapeamento.Status);
        Assert.Equal(codigo, mapeamento.Code);
        Assert.Equal("O calendário não cobre o prazo de recurso", mapeamento.Title);
    }
}

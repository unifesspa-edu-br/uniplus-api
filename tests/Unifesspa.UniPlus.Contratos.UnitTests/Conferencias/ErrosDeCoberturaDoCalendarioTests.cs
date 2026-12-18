namespace Unifesspa.UniPlus.Contratos.UnitTests.SolutionRules;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Contratos.UnitTests.Hosting;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

public sealed class ErrosDeCoberturaDoCalendarioTests
{
    [Theory]
    [InlineData("CalendarioVigente.CoberturaNaoDeclarada", "uniplus.selecao.calendario_vigente.cobertura_nao_declarada", "O calendário vigente não declara a cobertura")]
    [InlineData("CalendarioDiasUteisCongelado.CoberturaInvertida", "uniplus.selecao.calendario_dias_uteis_congelado.cobertura_invertida", "Cobertura do calendário invertida")]
    [InlineData("CalendarioDiasUteisCongelado.DiaForaDaCobertura", "uniplus.selecao.calendario_dias_uteis_congelado.dia_fora_da_cobertura", "Dia não útil fora da cobertura do calendário")]
    public void ErroDeCobertura_MapeadoPara422(string dominio, string codigo, string titulo)
    {
        IEnumerable<KeyValuePair<string, DomainErrorMapping>> mapeamentos = HostsDoProdutoIniciados.Executaveis
            .SelectMany(executavel => HostsDoProdutoIniciados.Obter(executavel).ProvedorDeServicos.GetServices<IDomainErrorRegistration>())
            .SelectMany(registro => registro.GetMappings());
        DomainErrorMapping mapeamento = mapeamentos.Last(par => par.Key == dominio).Value;
        mapeamento.Status.Should().Be(StatusCodes.Status422UnprocessableEntity);
        mapeamento.Code.Should().Be(codigo);
        mapeamento.Title.Should().Be(titulo);
    }
}

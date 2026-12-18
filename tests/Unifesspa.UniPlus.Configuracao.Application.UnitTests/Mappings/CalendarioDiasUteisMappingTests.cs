namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Mappings;

using System.Linq.Expressions;
using System.Reflection;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

public sealed class CalendarioDiasUteisMappingTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mapeamentos_CoberturaDeclaradaOuAusente_PreservamDatas(bool declarada)
    {
        DateOnly inicio = new(2027, 1, 1);
        DateOnly fim = new(2027, 12, 31);
        CalendarioDiasUteis calendario = CriarCalendario(inicio, fim, declarada);
        CalendarioDiasUteisDto detalhe = calendario.ToDto();
        CalendarioDiasUteisResumoDto resumo = calendario.ToResumoDto();
        detalhe.InicioDaCobertura.Should().Be(declarada ? inicio : null);
        detalhe.FimDaCobertura.Should().Be(declarada ? fim : null);
        resumo.InicioDaCobertura.Should().Be(declarada ? inicio : null);
        resumo.FimDaCobertura.Should().Be(declarada ? fim : null);
    }

    private static CalendarioDiasUteis CriarCalendario(DateOnly inicio, DateOnly fim, bool declarada)
    {
        CalendarioDiasUteis calendario = CalendarioDiasUteis.Criar("2027", inicio, fim,
            [new DiaNaoUtilCriacao("NACIONAL", null, null, null, inicio, "Ano novo")]).Value!;
        if (!declarada)
        {
            DefinirCobertura(calendario, null);
        }
        return calendario;
    }

    private static void DefinirCobertura(CalendarioDiasUteis calendario, CoberturaDoCalendario? cobertura)
    {
        PropertyInfo propriedade = typeof(CalendarioDiasUteis).GetTypeInfo().DeclaredProperties.Single(p => p.Name == nameof(CalendarioDiasUteis.Cobertura));
        Expression.Lambda<Action>(Expression.Call(Expression.Constant(calendario), propriedade.SetMethod!, Expression.Constant(cobertura, typeof(CoberturaDoCalendario)))).Compile()();
    }
}

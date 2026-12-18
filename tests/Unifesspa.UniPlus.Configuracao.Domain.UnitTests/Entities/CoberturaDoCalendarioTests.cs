namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using System.Linq.Expressions;
using System.Reflection;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class CoberturaDoCalendarioTests
{
    private static readonly DateOnly Inicio = new(2026, 1, 1);
    private static readonly DateOnly Fim = new(2026, 12, 31);

    [Fact]
    public void Conferir_IntervaloValido_IncluiExtremos()
    {
        CoberturaDoCalendario cobertura = CoberturaDoCalendario.Conferir(Inicio, Fim).Value!;
        cobertura.Contem(Inicio).Should().BeTrue();
        cobertura.Contem(Fim).Should().BeTrue();
        cobertura.Contem(Inicio.AddDays(-1)).Should().BeFalse();
        cobertura.Contem(Fim.AddDays(1)).Should().BeFalse();
        CoberturaDoCalendario.Conferir(Inicio, Inicio).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Conferir_DatasAusentes_AcumulaCamposObrigatorios()
    {
        Result<CoberturaDoCalendario> resultado = CoberturaDoCalendario.Conferir(null, null);
        resultado.Errors.Select(erro => erro.Field).Should().Equal("inicioDaCobertura", "fimDaCobertura");
        resultado.Errors.Should().OnlyContain(erro => erro.Error.Code == CodigosDeValidacao.Obrigatorio);
        CoberturaDoCalendario.Conferir(Inicio, null).Errors.Should().ContainSingle();
        CoberturaDoCalendario.Conferir(null, Fim).Errors.Should().ContainSingle();
    }

    [Fact]
    public void Conferir_IntervaloInvertido_RecusaFim()
    {
        FieldError erro = CoberturaDoCalendario.Conferir(Fim, Inicio).Errors.Single();
        erro.Field.Should().Be("fimDaCobertura");
        erro.Error.Code.Should().Be(CalendarioDiasUteisErrorCodes.CoberturaInvertida);
    }

    [Fact]
    public void Criar_DiasForaDaCobertura_RecusaAmbos()
    {
        Result<CalendarioDiasUteis> resultado = CalendarioDiasUteis.Criar("v1", Inicio, Fim, [Dia(Inicio.AddDays(-1)), Dia(Fim.AddDays(1))]);
        resultado.Errors.Select(erro => erro.Field).Should().Equal("diasNaoUteis[0].data", "diasNaoUteis[1].data");
        resultado.Errors.Should().OnlyContain(erro => erro.Error.Code == CalendarioDiasUteisErrorCodes.DiaForaDaCobertura);
    }

    [Fact]
    public void Criar_DiasNosExtremos_Aceita()
    {
        CalendarioDiasUteis.Criar("v1", Inicio, Fim, [Dia(Inicio), Dia(Fim)]).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Criar_VersaoCoberturaEDiaInvalidos_AcumulaNaOrdem()
    {
        Result<CalendarioDiasUteis> resultado = CalendarioDiasUteis.Criar(null, null, null, [Dia(default)]);
        resultado.Errors.Select(erro => erro.Field).Should().Equal("versaoDoCalendario", "inicioDaCobertura", "fimDaCobertura", "diasNaoUteis[0].data");
    }

    [Fact]
    public void IncluirDiaNaoUtil_DataForaEDescricaoInvalida_AcumulaRecusas()
    {
        CalendarioDiasUteis calendario = CalendarioDiasUteis.Criar("v1", Inicio, Fim, [Dia(Inicio)]).Value!;
        DiaNaoUtilCriacao item = Dia(Fim.AddDays(1)) with { Descricao = "" };
        Result<DiaNaoUtil> resultado = calendario.IncluirDiaNaoUtil(item);
        resultado.Errors.Select(erro => erro.Field).Should().Equal("item.descricao", "item.data");
        resultado.Errors[1].Error.Code.Should().Be(CalendarioDiasUteisErrorCodes.DiaForaDaCobertura);
    }

    [Fact]
    public void Operacoes_CalendarioAntigo_RecusamCoberturaNaoDeclarada()
    {
        CalendarioDiasUteis calendario = CalendarioDiasUteis.Criar("v1", Inicio, Fim, [Dia(Inicio)]).Value!;
        calendario.MarcarVigente();
        DefinirCobertura(calendario, null);
        calendario.IncluirDiaNaoUtil(Dia(default)).Errors.Should().Contain(erro => erro.Error.Code == CalendarioDiasUteisErrorCodes.CoberturaNaoDeclarada);
        calendario.MarcarVigente().Errors.Select(erro => erro.Error.Code).Should().Equal(CalendarioDiasUteisErrorCodes.JaVigente, CalendarioDiasUteisErrorCodes.CoberturaNaoDeclarada);
        calendario.MarcarNaoVigente();
        calendario.MarcarVigente().Errors.Should().ContainSingle(erro => erro.Error.Code == CalendarioDiasUteisErrorCodes.CoberturaNaoDeclarada);
    }

    private static DiaNaoUtilCriacao Dia(DateOnly data) => new("NACIONAL", null, null, null, data, "Feriado");

    private static void DefinirCobertura(CalendarioDiasUteis calendario, CoberturaDoCalendario? cobertura)
    {
        PropertyInfo propriedade = typeof(CalendarioDiasUteis).GetTypeInfo().DeclaredProperties.Single(p => p.Name == nameof(CalendarioDiasUteis.Cobertura));
        Expression.Lambda<Action>(Expression.Call(Expression.Constant(calendario), propriedade.SetMethod!, Expression.Constant(cobertura, typeof(CoberturaDoCalendario)))).Compile()();
    }
}

namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.API.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class CalendarioDiasUteisErrorMappingsTests
{
    [Fact]
    public void Mapeamentos_ErrosDeCobertura_PublicamContrato()
    {
        CoberturaDoCalendario cobertura = CoberturaDoCalendario.Conferir(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)).Value!;
        Conferir(CoberturaDoCalendario.Conferir(new DateOnly(2026, 12, 31), new DateOnly(2026, 1, 1)).Errors.Single(), CalendarioDiasUteisErrorCodes.CoberturaInvertida, "cobertura_invertida", "Fim da cobertura anterior ao início", "O último dia coberto deve ser igual ou posterior ao primeiro dia coberto.");
        Conferir(cobertura.ConferirDia("item", new DateOnly(2027, 1, 1))!, CalendarioDiasUteisErrorCodes.DiaForaDaCobertura, "dia_fora_da_cobertura", "Dia não útil fora da cobertura do calendário", "A data do dia não útil está fora do período coberto pelo calendário.");
        Conferir(CoberturaDoCalendario.RecusarAusencia(), CalendarioDiasUteisErrorCodes.CoberturaNaoDeclarada, "cobertura_nao_declarada", "Calendário sem cobertura declarada", "Este calendário não declara o período que cobre. Cadastre um novo calendário com a cobertura e marque-o como vigente.");
    }

    private static void Conferir(FieldError erro, string codigo, string sufixo, string titulo, string detalhe)
    {
        erro.Error.Code.Should().Be(codigo);
        erro.Error.Message.Should().Be(detalhe);
        DomainErrorMapping mapeamento = CalendarioDiasUteisErrorMappings.Todos.Single(item => item.Key == codigo).Value;
        mapeamento.Status.Should().Be(422);
        mapeamento.Code.Should().Be($"uniplus.configuracao.calendario_dias_uteis.{sufixo}");
        mapeamento.Title.Should().Be(titulo);
    }
}

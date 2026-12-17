namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PeriodoDaSubstituicaoEmCursoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(23, true)]
    [InlineData(24, false)]
    public void EmCursoNoInstante_RespeitaInicioInclusivoEFimExclusivo(int horas, bool esperado)
    {
        SubstituicaoNaBanca substituicao = Criar();
        SubstituicaoNaBanca.EmCursoNoInstante(Inicio.AddHours(horas)).Compile()(substituicao).Should().Be(esperado);
    }

    [Fact]
    public void EmCursoNoInstante_SubstituicaoComFimAntecipado_DeixaDeValerNoFim()
    {
        SubstituicaoNaBanca substituicao = Criar();
        substituicao.AnteciparFim(Inicio.AddHours(2)).IsSuccess.Should().BeTrue();
        SubstituicaoNaBanca.EmCursoNoInstante(Inicio.AddHours(2)).Compile()(substituicao).Should().BeFalse();
    }

    private static SubstituicaoNaBanca Criar() => SubstituicaoNaBanca.Criar(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PeriodoDaSubstituicao.Criar(Inicio, Inicio.AddDays(1)),
        new PessoaDaBanca("emissor-de-teste", "conta-de-teste"), TextoSensivelCifrado.Reidratar([1, 2]), Inicio);
}

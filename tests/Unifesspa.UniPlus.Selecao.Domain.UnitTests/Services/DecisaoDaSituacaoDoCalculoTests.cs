namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class DecisaoDaSituacaoDoCalculoTests
{
    private static readonly DateTimeOffset Instante = new(2027, 1, 21, 18, 10, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset HaPouco = Instante.AddMinutes(-4);
    private static readonly DateTimeOffset HaCincoMinutos = Instante.AddMinutes(-5);
    private static readonly IReadOnlyList<DomainError> Nada = [];
    private static readonly IReadOnlyList<DomainError> Impedimento = [new("Teste.Impedimento", "Há um impedimento.")];

    [Fact(DisplayName = "O que impede calcular vem primeiro, mesmo com confirmação à espera: sem cálculo, o cálculo está impedido")]
    public void Impedido_SemCalculo()
    {
        SituacaoDecidida decidida = Decidir(null, new(null, Impedimento), HaPouco);

        decidida.Should().Be(new SituacaoDecidida(SituacaoDaClassificacaoDoItem.CalculoImpedido, null, null, null, Impedimento));
    }

    [Theory(DisplayName = "Com cálculo, o que impede calcular mantém a situação dele, desatualizada pela pendência, e vence a confirmação à espera")]
    [InlineData(SituacaoDoCalculo.Concluido, SituacaoDaClassificacaoDoItem.Calculada)]
    [InlineData(SituacaoDoCalculo.InterrompidoPorEmpate, SituacaoDaClassificacaoDoItem.InterrompidaPorEmpate)]
    public void Impedido_ComCalculo(SituacaoDoCalculo doCalculo, SituacaoDaClassificacaoDoItem esperada)
    {
        UltimoCalculoDaClassificacao ultimo = Ultimo(doCalculo);

        SituacaoDecidida decidida = Decidir(ultimo, new(MotivoDaDesatualizacaoDoCalculo.DadosComPendencia, Impedimento), HaPouco);

        decidida.Should().Be(new SituacaoDecidida(esperada, ultimo.Id, true, MotivoDaDesatualizacaoDoCalculo.DadosComPendencia, Impedimento));
    }

    [Fact(DisplayName = "Com os dados iguais aos do último cálculo, ele vale, ainda que haja confirmação à espera")]
    public void DadosIguais_VenceAConfirmacao()
    {
        UltimoCalculoDaClassificacao ultimo = Ultimo(SituacaoDoCalculo.Concluido);

        SituacaoDecidida decidida = Decidir(ultimo, new(null, Nada), HaPouco);

        decidida.Should().Be(new SituacaoDecidida(SituacaoDaClassificacaoDoItem.Calculada, ultimo.Id, false, null, Nada));
    }

    [Fact(DisplayName = "A confirmação à espera há menos de cinco minutos é cálculo em andamento, sem cálculo anterior")]
    public void EmAndamento_SemCalculo() =>
        Decidir(null, new(null, Nada), HaPouco).Should().Be(
            new SituacaoDecidida(SituacaoDaClassificacaoDoItem.EmAndamento, null, null, null, Nada));

    [Fact(DisplayName = "Em andamento sobre um cálculo anterior, ele é apontado como desatualizado")]
    public void EmAndamento_ComCalculo()
    {
        UltimoCalculoDaClassificacao ultimo = Ultimo(SituacaoDoCalculo.Concluido);

        SituacaoDecidida decidida = Decidir(ultimo, new(MotivoDaDesatualizacaoDoCalculo.DadosAlterados, Nada), HaPouco);

        decidida.Should().Be(new SituacaoDecidida(
            SituacaoDaClassificacaoDoItem.EmAndamento, ultimo.Id, true, MotivoDaDesatualizacaoDoCalculo.DadosAlterados, Nada));
    }

    [Theory(DisplayName = "Aos cinco minutos a confirmação à espera passa a cálculo não concluído, com ou sem cálculo anterior")]
    [InlineData(true)]
    [InlineData(false)]
    public void NaoConcluida(bool comCalculo)
    {
        UltimoCalculoDaClassificacao? ultimo = comCalculo ? Ultimo(SituacaoDoCalculo.Concluido) : null;
        MotivoDaDesatualizacaoDoCalculo? motivo = comCalculo ? MotivoDaDesatualizacaoDoCalculo.DadosAlterados : null;

        SituacaoDecidida decidida = Decidir(ultimo, new(motivo, Nada), HaCincoMinutos);

        decidida.Should().Be(new SituacaoDecidida(
            SituacaoDaClassificacaoDoItem.NaoConcluida, ultimo?.Id, comCalculo ? true : null, motivo, Nada));
    }

    [Fact(DisplayName = "Sem impedimento, sem cálculo e sem confirmação à espera, a classificação não foi calculada")]
    public void NaoCalculada() =>
        Decidir(null, new(null, Nada), null).Should().Be(
            new SituacaoDecidida(SituacaoDaClassificacaoDoItem.NaoCalculada, null, null, null, Nada));

    [Theory(DisplayName = "Sem nada que vença, o cálculo desatualizado mantém a situação dele; sem reler as inscrições, sem causas")]
    [InlineData(MotivoDaDesatualizacaoDoCalculo.EditalRetificado, false)]
    [InlineData(MotivoDaDesatualizacaoDoCalculo.FormaDeCalcularAlterada, false)]
    [InlineData(MotivoDaDesatualizacaoDoCalculo.DadosAlterados, true)]
    public void Desatualizada(MotivoDaDesatualizacaoDoCalculo motivo, bool releu)
    {
        UltimoCalculoDaClassificacao ultimo = Ultimo(SituacaoDoCalculo.InterrompidoPorEmpate);
        IReadOnlyList<DomainError>? causas = releu ? Nada : null;

        SituacaoDecidida decidida = Decidir(ultimo, new(motivo, causas), null);

        decidida.Should().Be(new SituacaoDecidida(SituacaoDaClassificacaoDoItem.InterrompidaPorEmpate, ultimo.Id, true, motivo, causas));
    }

    private static SituacaoDecidida Decidir(UltimoCalculoDaClassificacao? ultimo, CalculoComparado comparado, DateTimeOffset? confirmadaEm) =>
        DecisaoDaSituacaoDoCalculo.Decidir(ultimo, comparado, confirmadaEm, Instante);

    private static UltimoCalculoDaClassificacao Ultimo(SituacaoDoCalculo situacao) => new(
        Guid.CreateVersion7(), 1, Guid.CreateVersion7(), situacao, new string('a', 64), new string('b', 64), Instante.AddDays(-1), 1);
}

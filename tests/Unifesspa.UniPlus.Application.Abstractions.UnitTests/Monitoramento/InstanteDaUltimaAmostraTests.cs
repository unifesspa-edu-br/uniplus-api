namespace Unifesspa.UniPlus.Application.Abstractions.UnitTests.Monitoramento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Monitoramento;

public sealed class InstanteDaUltimaAmostraTests
{
    private static readonly DateTimeOffset Agora = new(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Sem amostra, a idade conta desde a criação")]
    public void SemAmostra_ContaDesdeACriacao()
    {
        RelogioAvancavel relogio = new(Agora);
        InstanteDaUltimaAmostra instante = new(relogio);

        relogio.Avancar(TimeSpan.FromSeconds(30));

        instante.IdadeEmSegundos().Should().Be(30);
    }

    [Fact(DisplayName = "Depois de uma amostra, a idade recomeça do instante da amostra")]
    public void DepoisDeUmaAmostra_ContaDaAmostra()
    {
        RelogioAvancavel relogio = new(Agora);
        InstanteDaUltimaAmostra instante = new(relogio);

        relogio.Avancar(TimeSpan.FromMinutes(1));
        instante.Registrar();

        relogio.Avancar(TimeSpan.FromSeconds(45));

        instante.IdadeEmSegundos().Should().Be(45);
    }

    [Fact(DisplayName = "O instante informado é o que conta, sem ler o relógio para ele")]
    public void InstanteInformado_ContaDoInformado()
    {
        RelogioAvancavel relogio = new(Agora);
        InstanteDaUltimaAmostra instante = new(relogio);

        instante.Registrar(Agora.AddSeconds(-60));

        relogio.Avancar(TimeSpan.FromSeconds(15));

        instante.IdadeEmSegundos().Should().Be(75);
    }

    [Fact(DisplayName = "Relógio que volta no tempo dá zero, nunca negativo")]
    public void RelogioQueVoltaNoTempo_DaZero()
    {
        RelogioAvancavel relogio = new(Agora);
        InstanteDaUltimaAmostra instante = new(relogio);

        relogio.Avancar(TimeSpan.FromMinutes(2));
        instante.Registrar();
        relogio.Atrasar(TimeSpan.FromHours(1));

        instante.IdadeEmSegundos().Should().Be(0);
    }

    private sealed class RelogioAvancavel(DateTimeOffset inicio) : TimeProvider
    {
        private DateTimeOffset _agora = inicio;

        public override DateTimeOffset GetUtcNow() => _agora;

        public void Avancar(TimeSpan intervalo) => _agora += intervalo;

        public void Atrasar(TimeSpan intervalo) => _agora -= intervalo;
    }
}

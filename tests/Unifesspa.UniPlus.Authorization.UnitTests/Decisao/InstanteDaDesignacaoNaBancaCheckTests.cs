namespace Unifesspa.UniPlus.Authorization.UnitTests.Decisao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;

using static Unifesspa.UniPlus.Authorization.UnitTests.Decisao.CenariosDeDecisao;

public sealed class InstanteDaDesignacaoNaBancaCheckTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(35_999_999_999, true)]
    [InlineData(36_000_000_000, false)]
    public async Task CheckAsync_NosLimitesDaVigencia_AprovaSomenteNoPeriodo(long ticksDepoisDoInicio, bool aprovado)
    {
        Guid processo = Guid.CreateVersion7();
        VinculosDaBanca banca = VinculosDaBanca.From(Guid.CreateVersion7(), Guid.CreateVersion7()).Value!;
        DesignacoesEmMemoria designacoes = new DesignacoesEmMemoria().Designar(processo, banca, Inicio, Inicio.AddHours(1));
        DesignacaoNaBancaCheck verificacao = new(designacoes, new RelogioFixo(Inicio.AddTicks(ticksDepoisDoInicio)));
        ResourceContext recurso = Resource(processoId: processo).ComVinculosDaBanca(banca);

        CheckResult resultado = await verificacao.CheckAsync(Sujeito(), Requisito(), recurso, Requisicao(), CancellationToken.None);

        resultado.Passou.Should().Be(aprovado);
    }

    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }
}

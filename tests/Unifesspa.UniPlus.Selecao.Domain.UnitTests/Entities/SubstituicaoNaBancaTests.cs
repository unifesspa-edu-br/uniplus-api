namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SubstituicaoNaBancaTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static TextoSensivelCifrado Motivo() => TextoSensivelCifrado.Reidratar([1, 2]);
    private static PessoaDaBanca Pessoa() => new("emissor-de-teste", "conta-de-teste");
    private static SubstituicaoNaBanca Criar() => SubstituicaoNaBanca.Criar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PeriodoDaSubstituicao.Criar(Inicio, Inicio.AddDays(2)), Pessoa(), Motivo(), Inicio.AddDays(-1));

    [Fact]
    public void Criar_PeriodoValido_RegistraDados()
    {
        SubstituicaoNaBanca substituicao = Criar();
        substituicao.RegistradaEm.Should().Be(Inicio.AddDays(-1));
        substituicao.IniciadaEm.Should().Be(Inicio);
        substituicao.EncerradaEm.Should().Be(Inicio.AddDays(2));
        substituicao.RegistradaPorContaId.Should().Be("conta-de-teste");
    }

    [Fact]
    public void Criar_FimIgualAoInicio_Recusa()
    {
        FluentActions.Invoking(() => PeriodoDaSubstituicao.Criar(Inicio, Inicio)).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Criar_FimAnteriorAoInicio_Recusa()
    {
        FluentActions.Invoking(() => PeriodoDaSubstituicao.Criar(Inicio, Inicio.AddDays(-1))).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Criar_PeriodoJaEsvaziado_Recusa()
    {
        PeriodoDaSubstituicao vazio = PeriodoDaSubstituicao.Criar(Inicio, Inicio.AddDays(2)).AnteciparFim(Inicio);

        FluentActions.Invoking(() => SubstituicaoNaBanca.Criar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), vazio, Pessoa(), Motivo(), Inicio))
            .Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Criar_MesmaDesignacao_Recusa()
    {
        Guid designacao = Guid.NewGuid();
        FluentActions.Invoking(() => SubstituicaoNaBanca.Criar(Guid.NewGuid(), designacao, designacao, PeriodoDaSubstituicao.Criar(Inicio, Inicio.AddDays(1)), Pessoa(), Motivo(), Inicio)).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Criar_MotivoNulo_Recusa()
    {
        FluentActions.Invoking(() => SubstituicaoNaBanca.Criar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PeriodoDaSubstituicao.Criar(Inicio, Inicio.AddDays(1)), Pessoa(), null!, Inicio))
            .Should().Throw<ArgumentNullException>().WithParameterName("motivo");
    }

    [Fact]
    public void Criar_MotivoCifrado_PreservaBytesSemExporReferencia()
    {
        SubstituicaoNaBanca substituicao = Criar();
        byte[] copia = substituicao.MotivoCifrado;
        copia[0] = 9;
        substituicao.MotivoCifrado.Should().Equal(1, 2);
    }

    [Fact]
    public void AnteciparFim_DentroDoPeriodo_AtualizaFim()
    {
        SubstituicaoNaBanca substituicao = Criar();
        substituicao.AnteciparFim(Inicio.AddDays(1));
        substituicao.EncerradaEm.Should().Be(Inicio.AddDays(1));
    }

    [Fact]
    public void AnteciparFim_DepoisDoFim_Recusa()
    {
        SubstituicaoNaBanca substituicao = Criar();
        substituicao.AnteciparFim(Inicio.AddDays(3)).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void AnteciparFim_NoInicio_AnulaSubstituicao()
    {
        SubstituicaoNaBanca substituicao = Criar();
        substituicao.AnteciparFim(Inicio);
        substituicao.EncerradaEm.Should().Be(Inicio);
    }

    [Fact]
    public void AnteciparFim_AntesDoInicio_AnulaSubstituicao()
    {
        SubstituicaoNaBanca substituicao = Criar();
        substituicao.AnteciparFim(Inicio.AddDays(-1));
        substituicao.EncerradaEm.Should().Be(Inicio);
    }

    [Fact]
    public void AnteciparFim_AnulacaoRepetida_Recusa()
    {
        SubstituicaoNaBanca substituicao = Criar();
        substituicao.AnteciparFim(Inicio.AddDays(-1));
        substituicao.AnteciparFim(Inicio.AddDays(-1)).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void AnteciparFim_NoFimAtual_Recusa()
    {
        SubstituicaoNaBanca substituicao = Criar();
        substituicao.AnteciparFim(Inicio.AddDays(2)).IsFailure.Should().BeTrue();
    }
}

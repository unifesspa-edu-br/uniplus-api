namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ReenvioDaDecisaoSobreNotaTests
{
    private static readonly PessoaDaBanca Pessoa = new("emissor", "conta");
    private static readonly DateTimeOffset Instante = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Registrar_DadosValidos_GuardaAutoriaEInstante()
    {
        Guid decisao = Guid.NewGuid();
        ReenvioDaDecisaoSobreNota reenvio = ReenvioDaDecisaoSobreNota.Registrar(decisao, Pessoa, Instante, ResultadoDoReenvioDaDecisao.Aplicada, null);
        reenvio.Id.Version.Should().Be(7);
        reenvio.DecisaoId.Should().Be(decisao);
        reenvio.ReenviadaPorEmissor.Should().Be(Pessoa.Emissor);
        reenvio.ReenviadaPorContaId.Should().Be(Pessoa.ContaId);
        reenvio.ReenviadaEm.Should().Be(Instante);
        reenvio.Causa.Should().BeNull();
    }

    [Fact]
    public void Registrar_DecisaoVazia_Recusa() =>
        FluentActions.Invoking(() => ReenvioDaDecisaoSobreNota.Registrar(Guid.Empty, Pessoa, Instante, ResultadoDoReenvioDaDecisao.Aplicada, null))
            .Should().Throw<ArgumentOutOfRangeException>();

    [Theory]
    [InlineData(ResultadoDoReenvioDaDecisao.Impedida)]
    [InlineData(ResultadoDoReenvioDaDecisao.Falhou)]
    public void Registrar_ResultadoSemCausa_Recusa(ResultadoDoReenvioDaDecisao resultado) =>
        FluentActions.Invoking(() => ReenvioDaDecisaoSobreNota.Registrar(Guid.NewGuid(), Pessoa, Instante, resultado, null))
            .Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(ResultadoDoReenvioDaDecisao.Aplicada)]
    [InlineData(ResultadoDoReenvioDaDecisao.JaAplicada)]
    public void Registrar_ResultadoAplicadoComCausa_Recusa(ResultadoDoReenvioDaDecisao resultado) =>
        FluentActions.Invoking(() => ReenvioDaDecisaoSobreNota.Registrar(Guid.NewGuid(), Pessoa, Instante, resultado, CausaDaDecisaoPorAplicar.FalhaTecnica))
            .Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(ResultadoDoReenvioDaDecisao.Aplicada)]
    [InlineData(ResultadoDoReenvioDaDecisao.JaAplicada)]
    [InlineData(ResultadoDoReenvioDaDecisao.Impedida)]
    [InlineData(ResultadoDoReenvioDaDecisao.Falhou)]
    public void Registrar_AplicacaoNaoConfirmada_Recusa(ResultadoDoReenvioDaDecisao resultado) =>
        FluentActions.Invoking(() => ReenvioDaDecisaoSobreNota.Registrar(Guid.NewGuid(), Pessoa, Instante, resultado, CausaDaDecisaoPorAplicar.AplicacaoNaoConfirmada))
            .Should().Throw<ArgumentException>();

    [Fact]
    public void Registrar_FalhaComOutraCausa_Recusa() =>
        FluentActions.Invoking(() => ReenvioDaDecisaoSobreNota.Registrar(Guid.NewGuid(), Pessoa, Instante,
            ResultadoDoReenvioDaDecisao.Falhou, CausaDaDecisaoPorAplicar.ConflitoDoInep)).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData(ResultadoDoReenvioDaDecisao.Impedida, CausaDaDecisaoPorAplicar.ConflitoDoInep)]
    [InlineData(ResultadoDoReenvioDaDecisao.Impedida, CausaDaDecisaoPorAplicar.ConfiguracaoIndisponivel)]
    [InlineData(ResultadoDoReenvioDaDecisao.Falhou, CausaDaDecisaoPorAplicar.FalhaTecnica)]
    public void Registrar_CausaAdmitida_GuardaCausa(ResultadoDoReenvioDaDecisao resultado, CausaDaDecisaoPorAplicar causa)
    {
        ReenvioDaDecisaoSobreNota reenvio = ReenvioDaDecisaoSobreNota.Registrar(Guid.NewGuid(), Pessoa, Instante, resultado, causa);
        reenvio.Resultado.Should().Be(resultado);
        reenvio.Causa.Should().Be(causa);
    }
}

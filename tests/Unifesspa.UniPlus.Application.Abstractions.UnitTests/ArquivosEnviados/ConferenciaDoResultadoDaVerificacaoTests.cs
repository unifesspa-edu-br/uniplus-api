namespace Unifesspa.UniPlus.Application.Abstractions.UnitTests.ArquivosEnviados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class ConferenciaDoResultadoDaVerificacaoTests
{
    [Theory]
    [InlineData(VeredictoDaVerificacao.NaoDefinido)]
    [InlineData((VeredictoDaVerificacao)999)]
    public void Validar_VeredictoDesconhecido_LancaExcecao(VeredictoDaVerificacao veredicto)
    {
        ResultadoDaVerificacaoDeArquivo resultado = CriarResultado(veredicto, "hash");
        Action acao = () => ConferenciaDoResultadoDaVerificacao.Validar(resultado);
        acao.Should().Throw<ResultadoDaVerificacaoInvalidoException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void Validar_VerificadoSemHash_LancaExcecao(string? hash)
    {
        ResultadoDaVerificacaoDeArquivo resultado = CriarResultado(VeredictoDaVerificacao.Verificado, hash);
        Action acao = () => ConferenciaDoResultadoDaVerificacao.Validar(resultado);
        acao.Should().Throw<ResultadoDaVerificacaoInvalidoException>();
    }

    [Theory]
    [InlineData(VeredictoDaVerificacao.Verificado, "hash")]
    [InlineData(VeredictoDaVerificacao.Recusado, null)]
    [InlineData(VeredictoDaVerificacao.ReenvioNecessario, null)]
    public void Validar_ResultadoRegistravel_NaoLancaExcecao(VeredictoDaVerificacao veredicto, string? hash)
    {
        ResultadoDaVerificacaoDeArquivo resultado = CriarResultado(veredicto, hash);
        Action acao = () => ConferenciaDoResultadoDaVerificacao.Validar(resultado);
        acao.Should().NotThrow();
    }

    private static ResultadoDaVerificacaoDeArquivo CriarResultado(VeredictoDaVerificacao veredicto, string? hash)
        => new(Guid.Empty, veredicto, MotivoDaRecusa.NaoSeAplica, hash, null, null);
}

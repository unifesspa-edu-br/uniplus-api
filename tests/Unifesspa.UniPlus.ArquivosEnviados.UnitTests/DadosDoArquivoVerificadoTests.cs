namespace Unifesspa.UniPlus.ArquivosEnviados.UnitTests;

using AwesomeAssertions;

public sealed class DadosDoArquivoVerificadoTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(101, 0)]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(1, 3)]
    public void Conferir_DadosInvalidos_Recusa(long tamanho, int defeito)
    {
        string hash = defeito == 1 ? "hash" : defeito == 2 ? new string('A', 64) : new string('a', 64);
        string chave = defeito == 3 ? "outra" : "prevista";
        Action acao = () => DadosDoArquivoVerificado.Conferir(tamanho, 100, hash, chave, "prevista");
        acao.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Conferir_DadosValidos_Aceita()
    {
        Action acao = () => DadosDoArquivoVerificado.Conferir(100, 100, new string('a', 64), "prevista", "prevista");
        acao.Should().NotThrow();
    }
}

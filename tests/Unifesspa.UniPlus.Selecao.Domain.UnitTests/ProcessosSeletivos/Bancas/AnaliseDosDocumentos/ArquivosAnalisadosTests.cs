namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

public sealed class ArquivosAnalisadosTests
{
    private static readonly string Frente = new('1', 64);
    private static readonly string Verso = new('2', 64);
    private static readonly string Outro = new('3', 64);

    [Fact]
    public void De_ConjuntoConhecido_CalculaSobreOsBytesEmOrdem()
    {
        // SHA-256 de 32 bytes 0x11 seguidos de 32 bytes 0x22.
        ArquivosAnalisados.De([Frente, Verso]).Should().Be(
            new ArquivosAnalisados(2, "5189c77d29fe5d546a045ec46986852785fea5c13ac7da9c115ff5fb6edf817c"));
    }

    [Fact]
    public void De_MesmosArquivosEmOutraOrdem_DaOMesmoValor() =>
        ArquivosAnalisados.De([Verso, Frente]).Should().Be(ArquivosAnalisados.De([Frente, Verso]));

    [Fact]
    public void De_ArquivoTrocadoAcrescentadoRetiradoOuRepetido_DaOutroValor()
    {
        ArquivosAnalisados original = ArquivosAnalisados.De([Frente, Verso]);
        string?[] outros =
        [
            ArquivosAnalisados.De([Frente, Outro]).Sha256DoConjunto,
            ArquivosAnalisados.De([Frente, Verso, Outro]).Sha256DoConjunto,
            ArquivosAnalisados.De([Frente]).Sha256DoConjunto,
            ArquivosAnalisados.De([Frente, Verso, Verso]).Sha256DoConjunto,
        ];

        outros.Should().NotContain(original.Sha256DoConjunto).And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void De_SemArquivo_NaoTemValor() => ArquivosAnalisados.De([]).Should().Be(new ArquivosAnalisados(0, null));
}

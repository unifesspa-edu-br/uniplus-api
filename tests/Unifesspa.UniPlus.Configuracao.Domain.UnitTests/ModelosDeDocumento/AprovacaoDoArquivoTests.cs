namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.ModelosDeDocumento;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;

public sealed class AprovacaoDoArquivoTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void RegistrarResultado_DadosInvalidos_PreservaEstado(int defeito)
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), TimeSpan.Zero).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        long tamanho = defeito == 0 ? 0 : 1;
        string hash = defeito == 1 ? "invalido" : new string('a', 64);
        string chave = defeito == 2 ? "outra" : arquivo.ChaveDefinitivaPrevista;
        Action acao = () => modelo.RegistrarResultadoDaVerificacao(arquivo.Id, tamanho, hash, DateTimeOffset.UnixEpoch, chave);
        acao.Should().Throw<ArgumentException>();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.EmVerificacao);
        arquivo.HashSha256.Should().BeNull();
    }

    [Fact]
    public void RegistrarResultado_DadosValidos_Confirma()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), TimeSpan.Zero).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 1, new string('a', 64), DateTimeOffset.UnixEpoch, arquivo.ChaveDefinitivaPrevista).Should().BeTrue();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Confirmado);
    }
}

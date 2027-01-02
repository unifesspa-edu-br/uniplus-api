namespace Unifesspa.UniPlus.Verificador.UnitTests;

using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Verificador.Antivirus;
using Unifesspa.UniPlus.Verificador.Configuracao;
using Unifesspa.UniPlus.Verificador.Contratos;
using Unifesspa.UniPlus.Verificador.Observabilidade;
using Unifesspa.UniPlus.Verificador.Verificacao;

public sealed class AntivirusEmDocumentosTests
{
    private const string AssinaturaDeTeste = "X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*";

    [Theory]
    [InlineData(FormatoDoArquivo.Docx)]
    [InlineData(FormatoDoArquivo.Xlsx)]
    [InlineData(FormatoDoArquivo.Odt)]
    [InlineData(FormatoDoArquivo.Ods)]
    public async Task Verificar_DocumentoComAssinaturaDeAmeaca_RecusaSemPromover(FormatoDoArquivo formato)
    {
        byte[] conteudo = [0x50, 0x4B, 0x03, 0x04, .. Encoding.ASCII.GetBytes(AssinaturaDeTeste), 0x00, 0xFF];
        ArmazenamentoFalso armazenamento = new() { Envio = Cenario.EnvioComETag(Cenario.ETag, conteudo.Length), Conteudo = conteudo };
        AntivirusDeTeste antivirus = new();
        VerificarArquivoHandler handler = CriarHandler(armazenamento, antivirus);
        ResultadoDaVerificacaoDeArquivo resultado = await handler.Verificar(Cenario.Pedido(formato), CancellationToken.None);
        resultado.Veredicto.Should().Be(VeredictoDaVerificacao.Recusado);
        resultado.Motivo.Should().Be(MotivoDaRecusa.NaoPassouNaVerificacaoDeSeguranca);
        antivirus.ConteudoRecebido.Should().Equal(conteudo);
        armazenamento.Promocoes.Should().Be(0);
    }

    private static VerificarArquivoHandler CriarHandler(ArmazenamentoFalso armazenamento, IClamd antivirus) =>
        new(new UmArmazenamentoParaTodos(armazenamento), new SenhaFalsa(), antivirus, new MetricasDoVerificador(Substitute.For<TimeProvider>()),
            Options.Create(new VerificadorOptions()), NullLogger<VerificarArquivoHandler>.Instance);

    private sealed class AntivirusDeTeste : IClamd
    {
        public byte[] ConteudoRecebido { get; private set; } = [];

        public async Task<ResultadoDoClamd> VerificarAsync(Stream conteudo, CancellationToken cancellationToken)
        {
            using MemoryStream copia = new();
            await conteudo.CopyToAsync(copia, cancellationToken);
            ConteudoRecebido = copia.ToArray();
            bool infectado = ConteudoRecebido.AsSpan().IndexOf(Encoding.ASCII.GetBytes(AssinaturaDeTeste)) >= 0;
            return new ResultadoDoClamd(infectado, infectado ? "Eicar-Test-Signature" : null);
        }

        public Task<DateTimeOffset> LerDataDaBaseAsync(CancellationToken cancellationToken) => Task.FromResult(DateTimeOffset.UnixEpoch);
    }
}

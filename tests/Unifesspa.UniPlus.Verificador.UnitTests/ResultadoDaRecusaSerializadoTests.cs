namespace Unifesspa.UniPlus.Verificador.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Antivirus;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>
/// O resultado que o verificador publica para um arquivo recusado, na forma serializada que chega à fila: diz o motivo
/// público e preserva o sigilo da chave do arquivo e do nome da ameaça.
/// </summary>
public sealed class ResultadoDaRecusaSerializadoTests
{
    private const string NomeDaAmeaca = "Eicar-Test-Signature";

    [Fact(DisplayName = "A recusa por ameaça publica o motivo e não publica o nome da ameaça, as chaves nem o ETag")]
    public async Task ArquivoRecusadoPeloClamd_MensagemTemOMotivoESemSegredos()
    {
        ArmazenamentoFalso armazenamento = new() { Envio = Cenario.EnvioComETag(Cenario.ETag), Conteudo = Cenario.Fixture("sem-senha.pdf") };
        ClamdFalso clamd = new() { Resposta = new ResultadoDoClamd(true, NomeDaAmeaca) };
        PedidoDeVerificacaoDeArquivo pedido = Cenario.Pedido();

        ResultadoDaVerificacaoDeArquivo resultado = await Cenario.Handler(armazenamento, clamd).Verificar(pedido, CancellationToken.None);

        string mensagem = ContratosDaVerificacaoSerializadosTests.Corpo(
            ContratosDaVerificacaoSerializadosTests.SerializadorDaComposicaoCompleta(), resultado);
        mensagem.Should().Contain($"\"motivo\":{(int)MotivoDaRecusa.NaoPassouNaVerificacaoDeSeguranca}");
        mensagem.Should().NotContain(NomeDaAmeaca).And.NotContain(pedido.ChaveDeEnvio).And.NotContain(pedido.ChaveDefinitiva).And.NotContain(Cenario.ETag);
    }
}

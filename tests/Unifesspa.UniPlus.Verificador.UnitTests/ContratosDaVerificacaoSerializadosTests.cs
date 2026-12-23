namespace Unifesspa.UniPlus.Verificador.UnitTests;

using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Verificador.Contratos;
using Unifesspa.UniPlus.Verificador.Hosting;

using Wolverine;
using Wolverine.Runtime;
using Wolverine.Runtime.Serialization;

/// <summary>
/// O corpo que o verificador grava nas filas é o contrato com a API e com os consumidores: o pedido e o resultado reais,
/// com todos os campos e todos os valores das enumerações, serializados pela configuração efetiva do Wolverine, são
/// iguais ao corpo de referência.
/// </summary>
public sealed class ContratosDaVerificacaoSerializadosTests
{
    private const string ArquivoDeReferencia = "mensagens-serializadas.txt";

    private static readonly Guid ArquivoId = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

    [Fact(DisplayName = "O pedido e o resultado serializados pelo Wolverine do verificador são iguais ao corpo de referência")]
    public void Serializar_PedidoEResultadoReais_IguaisAoCorpoDeReferencia()
    {
        IMessageSerializer serializador = SerializadorDaComposicaoCompleta();

        string[] obtido = [.. Mensagens().Select(m => $"{m.Nome} {Corpo(serializador, m.Mensagem)}")];

        obtido.Should().Equal(File.ReadAllLines(Path.Join(AppContext.BaseDirectory, "Fixtures", ArquivoDeReferencia)));
    }

    internal static IEnumerable<(string Nome, object Mensagem)> Mensagens() =>
        [.. Pedidos(), .. ResultadosPorVeredictoEMotivo(), .. ResultadosVerificadosPorFormato(), .. MensagensDaComparacaoComOOriginal()];

    private static IEnumerable<(string Nome, object Mensagem)> MensagensDaComparacaoComOOriginal() =>
    [
        ("pedido/com-inicio-esperado", new PedidoDeVerificacaoDeArquivo(
            ArquivoId, "envio/chave", "\"etag-confirmado\"", "definitivo/chave", FormatoDoArquivo.Pdf, 2048)
            { InicioEsperado = new InicioEsperado(1024, "ab12") }),
        ("resultado/com-inicio-conferido", new ResultadoDaVerificacaoDeArquivo(
            ArquivoId, VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica, "ab12", 2048, FormatoDoArquivo.Pdf, InicioConferido: true)),
    ];

    private static IEnumerable<(string Nome, object Mensagem)> Pedidos() =>
        from destino in Enum.GetValues<DestinoDoResultado>()
        from formato in Enum.GetValues<FormatoDoArquivo>()
        select (
            $"pedido/{destino}/{formato}",
            (object)new PedidoDeVerificacaoDeArquivo(ArquivoId, "envio/chave", "\"etag-confirmado\"", "definitivo/chave", formato, 20L * 1024 * 1024, destino));

    private static IEnumerable<(string Nome, object Mensagem)> ResultadosPorVeredictoEMotivo() =>
        from veredicto in Enum.GetValues<VeredictoDaVerificacao>()
        from motivo in Enum.GetValues<MotivoDaRecusa>()
        select (
            $"resultado/{veredicto}/{motivo}/sem-formato",
            (object)new ResultadoDaVerificacaoDeArquivo(ArquivoId, veredicto, motivo, null, null, null));

    private static IEnumerable<(string Nome, object Mensagem)> ResultadosVerificadosPorFormato() =>
        from formato in Enum.GetValues<FormatoDoArquivo>()
        select (
            $"resultado/Verificado/{formato}",
            (object)new ResultadoDaVerificacaoDeArquivo(ArquivoId, VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica, "ab12", 2048, formato));

    [Fact(DisplayName = "Pedido gravado na fila sem o campo do original esperado continua sendo lido, sem comparação")]
    public void Ler_PedidoSemOCampoDoOriginal_DevolveSemComparacao()
    {
        byte[] corpo = Encoding.UTF8.GetBytes(
            """{"arquivoId":"0f8fad5b-d9cb-469f-a165-70867728950e","chaveDeEnvio":"envio/chave","eTag":"e","chaveDefinitiva":"definitivo/chave","formatoDeclarado":1,"tamanhoMaximoBytes":2048,"destino":2}""");

        object lido = SerializadorDaComposicaoCompleta().ReadFromData(typeof(PedidoDeVerificacaoDeArquivo), new() { Data = corpo });

        lido.Should().Be(new PedidoDeVerificacaoDeArquivo(
            ArquivoId, "envio/chave", "e", "definitivo/chave", FormatoDoArquivo.Pdf, 2048, DestinoDoResultado.Configuracao));
    }

    [Fact(DisplayName = "Pedido com um campo que esta versão não conhece é lido sem ele")]
    public void Ler_PedidoComCampoDesconhecido_IgnoraOCampo()
    {
        byte[] corpo = Encoding.UTF8.GetBytes(
            """{"arquivoId":"0f8fad5b-d9cb-469f-a165-70867728950e","chaveDeEnvio":"envio/chave","eTag":"e","chaveDefinitiva":"definitivo/chave","formatoDeclarado":1,"tamanhoMaximoBytes":2048,"destino":2,"campoDeVersaoPosterior":{"tamanhoBytes":1}}""");

        object lido = SerializadorDaComposicaoCompleta().ReadFromData(typeof(PedidoDeVerificacaoDeArquivo), new() { Data = corpo });

        lido.Should().Be(new PedidoDeVerificacaoDeArquivo(
            ArquivoId, "envio/chave", "e", "definitivo/chave", FormatoDoArquivo.Pdf, 2048, DestinoDoResultado.Configuracao));
    }

    [Fact(DisplayName = "Pedido e resultado com a comparação voltam iguais depois de gravados na fila")]
    public void Ler_MensagensDaComparacao_DevolveOsMesmosDados()
    {
        IMessageSerializer serializador = SerializadorDaComposicaoCompleta();

        foreach ((string nome, object mensagem) in MensagensDaComparacaoComOOriginal())
        {
            object lido = serializador.ReadFromData(mensagem.GetType(), new() { Data = serializador.WriteMessage(mensagem) });

            lido.Should().Be(mensagem, nome);
        }
    }

    [Fact(DisplayName = "Resultado gravado na fila sem dizer se comparou é lido como não comparado")]
    public void Ler_ResultadoSemOCampoDaComparacao_DevolveNaoComparado()
    {
        byte[] corpo = Encoding.UTF8.GetBytes(
            """{"arquivoId":"0f8fad5b-d9cb-469f-a165-70867728950e","veredicto":1,"motivo":0,"hashSha256":"ab12","tamanhoBytes":2048,"formato":1}""");

        object lido = SerializadorDaComposicaoCompleta().ReadFromData(typeof(ResultadoDaVerificacaoDeArquivo), new() { Data = corpo });

        lido.Should().BeOfType<ResultadoDaVerificacaoDeArquivo>().Which.InicioConferido.Should().BeFalse();
    }

    internal static string Corpo(IMessageSerializer serializador, object mensagem) =>
        Encoding.UTF8.GetString(serializador.WriteMessage(mensagem));

    internal static IMessageSerializer SerializadorDaComposicaoCompleta()
    {
        using IHost host = ConfiguracaoMinimaDoVerificador.Construir();

        return host.Services.GetRequiredService<IWolverineRuntime>().Options.DefaultSerializer;
    }
}

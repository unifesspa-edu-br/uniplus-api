namespace Unifesspa.UniPlus.Verificador.UnitTests;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Verificador.Antivirus;
using Unifesspa.UniPlus.Verificador.Armazenamento;
using Unifesspa.UniPlus.Verificador.Configuracao;
using Unifesspa.UniPlus.Verificador.Contratos;
using Unifesspa.UniPlus.Verificador.Hosting;
using Unifesspa.UniPlus.Verificador.Observabilidade;
using Unifesspa.UniPlus.Verificador.Pdf;
using Unifesspa.UniPlus.Verificador.Verificacao;

using Wolverine.Runtime;

public sealed class ComposicaoDoVerificadorTests
{
    [Theory(DisplayName = "A composição aceita buckets dos termos ausentes, vazios ou configurados")]
    [InlineData(null, null, "", "")]
    [InlineData("", "", "", "")]
    [InlineData("termos-envio", "termos-definitivo", "termos-envio", "termos-definitivo")]
    public void Construir_BucketsDosTermos_ConservaAConfiguracao(string? envio, string? definitivo, string esperadoEnvio, string esperadoDefinitivo)
    {
        using IHost host = ConstruirComBucketsDosTermos(envio, definitivo);
        ArmazenamentoOptions opcoes = host.Services.GetRequiredService<IOptions<VerificadorOptions>>().Value.Armazenamento;
        opcoes.BucketEnviosDosTermos.Should().Be(esperadoEnvio);
        opcoes.BucketArquivosDosTermos.Should().Be(esperadoDefinitivo);
    }

    [Theory(DisplayName = "Bucket de termo vazio deixa apenas o armazenamento de termos indisponível")]
    [InlineData("", "")]
    [InlineData(" ", "termos-definitivo")]
    [InlineData("termos-envio", "")]
    public void Construir_BucketDeTermoVazio_MantemArmazenamentoDosDocumentos(string envio, string definitivo)
    {
        using IHost host = ConstruirComBucketsDosTermos(envio, definitivo);
        IArmazenamentoPorDestino armazenamento = host.Services.GetRequiredService<IArmazenamentoPorDestino>();
        armazenamento.De(DestinoDoResultado.Selecao).Should().BeOfType<ArmazenamentoMinio>();
        Action termos = () => armazenamento.De(DestinoDoResultado.TermosDaBanca);
        termos.Should().Throw<ArmazenamentoException>().WithMessage("*configuração incompleta*");
    }

    private static IHost ConstruirComBucketsDosTermos(string? envio, string? definitivo)
    {
        string[] argumentos = [.. ConfiguracaoMinimaDoVerificador.Argumentos.Where(static a => !a.Contains("DosTermos=", StringComparison.Ordinal))];
        if (envio is not null)
        {
            argumentos = [.. argumentos, $"--Verificador:Armazenamento:BucketEnviosDosTermos={envio}"];
        }

        if (definitivo is not null)
        {
            argumentos = [.. argumentos, $"--Verificador:Armazenamento:BucketArquivosDosTermos={definitivo}"];
        }

        return ComposicaoDoVerificador.Construir(argumentos, RelogioEmMicrossegundos.DoSistema);
    }

    [Fact(DisplayName = "A configuração mínima válida constrói o host com os serviços do verificador, sem iniciá-lo")]
    public void Construir_ConfiguracaoMinima_ResolveOsServicosDoVerificador()
    {
        using IHost host = ConfiguracaoMinimaDoVerificador.Construir();

        IServiceProvider servicos = host.Services;
        servicos.GetRequiredService<IArmazenamentoPorDestino>().De(DestinoDoResultado.Selecao).Should().BeOfType<ArmazenamentoMinio>();
        servicos.GetRequiredService<IClamd>().Should().BeOfType<ClamdClient>();
        servicos.GetRequiredService<IConferenciaDaSenhaDoPdf>().Should().BeOfType<ConferenciaDaSenhaEmProcessoSeparado>();
        servicos.GetRequiredService<MetricasDoVerificador>().Should().NotBeNull();
        servicos.GetRequiredService<TimeProvider>().Should().NotBeNull();
        servicos.GetRequiredService<IWolverineRuntime>().Should().NotBeNull();
    }

    [Fact(DisplayName = "O processo de leitura do PDF é um só no serviço inteiro, porque é ele que lê um arquivo por vez")]
    public void Construir_ProcessoDeLeitura_EUmSoNoServico()
    {
        using IHost host = ConfiguracaoMinimaDoVerificador.Construir();

        host.Services.GetRequiredService<ProcessoDeLeitura>().Should().BeSameAs(host.Services.GetRequiredService<ProcessoDeLeitura>());
    }

    [Fact(DisplayName = "Sem o endereço do armazenamento, a construção recusa as opções do verificador")]
    public void Construir_SemEnderecoDoArmazenamento_RecusaAsOpcoes()
    {
        string[] semEndereco = [.. ConfiguracaoMinimaDoVerificador.Argumentos.Where(static a => !a.Contains("Endpoint=", StringComparison.Ordinal))];

        Action construcao = () => ComposicaoDoVerificador.Construir(semEndereco, RelogioEmMicrossegundos.DoSistema).Dispose();

        construcao.Should().Throw<OptionsValidationException>();
    }
}

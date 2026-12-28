namespace Unifesspa.UniPlus.Verificador.UnitTests;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Verificador.Antivirus;
using Unifesspa.UniPlus.Verificador.Armazenamento;
using Unifesspa.UniPlus.Verificador.Contratos;
using Unifesspa.UniPlus.Verificador.Hosting;
using Unifesspa.UniPlus.Verificador.Observabilidade;

using Wolverine.Runtime;

public sealed class ComposicaoDoVerificadorTests
{
    [Fact(DisplayName = "A configuração mínima válida constrói o host com os serviços do verificador, sem iniciá-lo")]
    public void Construir_ConfiguracaoMinima_ResolveOsServicosDoVerificador()
    {
        using IHost host = ConfiguracaoMinimaDoVerificador.Construir();

        IServiceProvider servicos = host.Services;
        servicos.GetRequiredService<IArmazenamentoPorDestino>().De(DestinoDoResultado.Selecao).Should().BeOfType<ArmazenamentoMinio>();
        servicos.GetRequiredService<IClamd>().Should().BeOfType<ClamdClient>();
        servicos.GetRequiredService<MetricasDoVerificador>().Should().NotBeNull();
        servicos.GetRequiredService<TimeProvider>().Should().NotBeNull();
        servicos.GetRequiredService<IWolverineRuntime>().Should().NotBeNull();
    }

    [Fact(DisplayName = "Sem o endereço do armazenamento, a construção recusa as opções do verificador")]
    public void Construir_SemEnderecoDoArmazenamento_RecusaAsOpcoes()
    {
        string[] semEndereco = [.. ConfiguracaoMinimaDoVerificador.Argumentos.Where(static a => !a.Contains("Endpoint=", StringComparison.Ordinal))];

        Action construcao = () => ComposicaoDoVerificador.Construir(semEndereco, RelogioEmMicrossegundos.DoSistema).Dispose();

        construcao.Should().Throw<OptionsValidationException>();
    }
}

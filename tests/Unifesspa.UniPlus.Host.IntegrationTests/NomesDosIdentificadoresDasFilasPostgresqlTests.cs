namespace Unifesspa.UniPlus.Host.IntegrationTests;

using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.API;

using Wolverine;
using Wolverine.Postgresql.Transport;

public sealed class NomesDosIdentificadoresDasFilasPostgresqlTests
{
    [Fact]
    public void FilasPostgresql_RegistradasNoHost_NaoColidemAposLimiteDoBanco()
    {
        IConfiguration configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["RabbitMq:Uri"] = "amqp://localhost:5672" })
            .Build();
        ServiceCollection servicos = new();
        Action<WolverineOptions> configurarSelecao = servicos.AddSelecaoMessaging(
            configuracao, Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder().Environment, RelogioEmMicrossegundos.DoSistema);
        WolverineOptions opcoes = new();
        ComposicaoDoRoteamentoDasMensagens.Configurar(opcoes, configuracao, configurarSelecao);
        string[] filas = opcoes.Transports.GetOrCreate<PostgresqlTransport>().Endpoints().Select(e => e.Uri.Host).ToArray();
        filas.Should().NotBeEmpty();
        filas.SelectMany(IdentificadoresDaFila).Select(LimitarA63Bytes).Should().OnlyHaveUniqueItems();
    }

    // O PostgreSQL corta identificadores em 63 bytes; com 41 caracteres ou mais na fila,
    // as chaves _id e _scheduled_id podem coincidir e impedir a subida do servidor.
    private static string[] IdentificadoresDaFila(string nome)
    {
        string fila = nome.Replace('-', '_');
        return [ $"pkey_wolverine_queue_{fila}_id", $"pkey_wolverine_queue_{fila}_scheduled_id",
            $"idx_wolverine_queue_{fila}_scheduled_execution_time", $"wolverine_queue_{fila}",
            $"wolverine_queue_{fila}_scheduled" ];
    }

    private static string LimitarA63Bytes(string nome)
    {
        StringBuilder resultado = new();
        int bytes = 0;
        foreach (Rune caractere in nome.EnumerateRunes())
        {
            bytes += caractere.Utf8SequenceLength;
            if (bytes > 63)
            {
                break;
            }
            resultado.Append(caractere);
        }
        return resultado.ToString();
    }
}

namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Storage;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

public sealed class RegistroDosArquivosVerificadosTests
{
    [Theory]
    [InlineData("BucketDeEnvio")]
    [InlineData("BucketDefinitivo")]
    [InlineData("AccessKey")]
    [InlineData("SecretKey")]
    public async Task AddUniPlusArquivosVerificados_ConfiguracaoIncompleta_FalhaNaPartida(string propriedade)
    {
        HostApplicationBuilder builder = CriarBuilder();
        builder.Configuration[$"ArquivosDoCandidato:{propriedade}"] = " ";
        builder.Services.AddUniPlusArquivosVerificados();
        using IHost host = builder.Build();
        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
    }

    [Fact]
    public void AddUniPlusArquivosVerificados_RegistroRepetido_CompartilhaInstancia()
    {
        HostApplicationBuilder builder = CriarBuilder();
        builder.Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        builder.Services.AddUniPlusStorage(builder.Configuration, builder.Environment);
        builder.Services.AddUniPlusArquivosVerificados().AddUniPlusArquivosVerificados();
        using IHost host = builder.Build();
        using IServiceScope scope = host.Services.CreateScope();
        IArmazenamentoDosArquivosVerificados primeiro = host.Services.GetRequiredService<IArmazenamentoDosArquivosVerificados>();
        Assert.Same(primeiro, scope.ServiceProvider.GetRequiredService<IArmazenamentoDosArquivosVerificados>());
        Assert.Single(host.Services.GetServices<IArmazenamentoDosArquivosVerificados>());
    }

    private static HostApplicationBuilder CriarBuilder()
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Storage:Endpoint"] = "localhost:9000",
            ["Storage:AccessKey"] = "chave-geral",
            ["Storage:SecretKey"] = "segredo-geral",
            ["ArquivosDoCandidato:BucketDeEnvio"] = "envio",
            ["ArquivosDoCandidato:BucketDefinitivo"] = "definitivo",
            ["ArquivosDoCandidato:AccessKey"] = "chave",
            ["ArquivosDoCandidato:SecretKey"] = "segredo",
        });
        return builder;
    }
}

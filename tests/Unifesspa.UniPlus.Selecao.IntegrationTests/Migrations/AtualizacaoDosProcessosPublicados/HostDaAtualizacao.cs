namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Npgsql;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class HostDaAtualizacao : IAsyncDisposable
{
    private readonly AmbienteDoHostDoMonolito _ambiente = new();
    private MonolitoApiFactory? _factory;
    private WebApplicationFactory<HostAssemblyMarker>? _host;
    private FakeConferenciaEnderecoGeo _conferenciaDeEndereco = new();

    internal HttpClient CriarCliente() => _host!.CreateClient();
    internal IServiceProvider Servicos => _host!.Services;

    internal async Task IniciarAsync(string conexao)
    {
        await _ambiente.IniciarAsync();
        _ambiente.Configurar(conexao);
        await CarregarMunicipiosAsync(conexao);
        _factory = new MonolitoApiFactory(conexao, wolverineEnabled: true);
        _host = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(ConfigurarServicos));
        _ = _host.Services;
    }

    private void ConfigurarServicos(IServiceCollection servicos)
    {
        servicos.Configure<EncryptionOptions>(opcoes =>
        {
            opcoes.Provider = "local";
            opcoes.LocalKey = Convert.ToBase64String(new byte[32]);
        });
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(
            new RelogioFixo(InstanteDoRetrato.Valor)));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(_conferenciaDeEndereco));
        servicos.AdicionarAdministradorDeProcessosDeTeste();
    }

    private async Task CarregarMunicipiosAsync(string conexao)
    {
        _conferenciaDeEndereco = new FakeConferenciaEnderecoGeo()
            .ComMunicipio("1504208", "PA", "Marabá").ComCep("68500000", "1504208", "PA");
        await using NpgsqlConnection banco = new(conexao);
        await banco.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT codigo_ibge, uf, nome FROM configuracao.municipios_da_base_legal_fada", banco);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        while (await leitor.ReadAsync())
            _conferenciaDeEndereco.ComMunicipio(leitor.GetString(0), leitor.GetString(1), leitor.GetString(2));
    }

    public async ValueTask DisposeAsync()
    {
        if (_host is not null) await _host.DisposeAsync();
        if (_factory is not null) await _factory.DisposeAsync();
        await _ambiente.DisposeAsync();
    }
}

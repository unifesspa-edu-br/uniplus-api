namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;

/// <summary>
/// A API sobre o banco da fixture, em que a configuração lida do processo publicado passa a ser a de um processo pelo ENEM com três
/// modalidades. É a que os cálculos de teste supõem, com as áreas das provas, as vagas e as listas de espera.
/// </summary>
internal static class HostDaConsultaDosPareceresDeTeste
{
    // O código que o Wolverine compila antes, com o Host, já cria os serviços originais: aqui ele é gerado de novo, com o trocado.
    internal static WebApplicationFactory<HostAssemblyMarker> Criar(CascadingFixture fixture) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.AddSingleton<ContagemDeLeituras>();
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IRegistroCodecsEnvelope>(
                static escopo => new CodecPeloEnem(escopo.GetRequiredService<ContagemDeLeituras>())));
            servicos.ConfigureWolverine(static opcoes =>
            {
                opcoes.CodeGeneration.AlwaysUseServiceLocationFor<IRegistroCodecsEnvelope>();
            });
        }));

    internal sealed class ContagemDeLeituras
    {
        private int _quantidade;

        internal int Quantidade => Volatile.Read(ref _quantidade);

        internal void Registrar() => Interlocked.Increment(ref _quantidade);
    }

    private sealed class CodecPeloEnem(ContagemDeLeituras contagem) : IRegistroCodecsEnvelope
    {
        private readonly EnvelopeCodec _publicado = new();

        public bool LeAVersao(string schemaVersion) => _publicado.LeAVersao(schemaVersion);

        public Result<EnvelopeReidratado> Reidratar(VersaoConfiguracao versao)
        {
            contagem.Registrar();
            Result<EnvelopeReidratado> lido = _publicado.Reidratar(versao);
            return lido.Value is { } registro
                ? Result<EnvelopeReidratado>.Success(new(
                    VersaoComTresModalidades.De(registro.Configuracao, [.. registro.Configuracao.Vagas.DistribuicaoVagas.Select(static oferta => oferta.OfertaCursoOrigemId)]),
                    registro.Dados, registro.HashDocumento, registro.FusoHorario, registro.Retificacao, registro.Conformidade, registro.DadosDeCatalogo))
                : lido;
        }
    }
}

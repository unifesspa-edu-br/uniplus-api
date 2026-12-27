namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>O reexame concluído no conteúdo do recurso consultado pela banca.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ReexameNoConteudoDoJulgamentoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Conteudo_ReexameConcluido_MostraConclusaoSemAutoria()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarAsync(fixture);
        Guid arquivo = await cenario.RecorrerComOLaudoAnexadoAsync();

        JsonElement conteudo = await cenario.ConsultarComoBancaAsync("conteudo");

        JsonElement recurso = conteudo.GetProperty("recursos").EnumerateArray().Should().ContainSingle().Subject;
        JsonElement documento = recurso.GetProperty("documentos").EnumerateArray().Should().ContainSingle().Subject;
        documento.GetProperty("arquivoId").GetGuid().Should().Be(arquivo);
        JsonElement reexame = documento.GetProperty("reexames").EnumerateArray().Should().ContainSingle().Subject;
        reexame.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("CONCLUIDO");
        ConferirConclusao(reexame.GetProperty("conclusao"), conteudo);
    }

    [Fact]
    public async Task Conteudo_ReexamePorConcluir_RecusaSemConteudo()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarAsync(fixture);
        await cenario.RecorrerAntesDoReexameAsync();

        using HttpResponseMessage resposta = await cenario.EnviarConsultaComoBancaAsync(fixture.Factory, "conteudo");

        await ConferirRecusaAsync(resposta);
    }

    [Fact]
    public async Task Conteudo_ArquivoVerificadoDuranteALeitura_MostraOInstanteInicial()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarAsync(fixture);
        Guid arquivo = await cenario.RecorrerAntesDoReexameAsync();
        await MudarArquivoAsync(arquivo, SituacaoDoArquivoDoCandidato.Recusado, null);
        AlteracaoDuranteALeitura alteracao = new(() => MudarArquivoAsync(
            arquivo, SituacaoDoArquivoDoCandidato.Verificado, ArquivoDaApresentacao.ChaveDefinitivaDe(arquivo)));
        await using WebApplicationFactory<HostAssemblyMarker> servidor = ServidorComAlteracao(alteracao);

        using HttpResponseMessage primeira = await cenario.EnviarConsultaComoBancaAsync(servidor, "conteudo");
        JsonElement conteudo = await CenarioDoRecursoPeloEndpoint.LerAsync(primeira, HttpStatusCode.OK);
        ConferirArquivoRecusado(conteudo, arquivo);
        using HttpResponseMessage segunda = await cenario.EnviarConsultaComoBancaAsync(servidor, "conteudo");
        await ConferirRecusaAsync(segunda);
        alteracao.Chamadas.Should().Be(1);
    }

    private static void ConferirArquivoRecusado(JsonElement conteudo, Guid arquivo)
    {
        JsonElement recurso = conteudo.GetProperty("recursos").EnumerateArray().Should().ContainSingle().Subject;
        JsonElement documento = recurso.GetProperty("documentos").EnumerateArray().Should().ContainSingle().Subject;
        documento.GetProperty("arquivoId").GetGuid().Should().Be(arquivo);
        documento.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("RECUSADO");
        JsonElement reexame = documento.GetProperty("reexames").EnumerateArray().Should().ContainSingle().Subject;
        reexame.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("NAO_REEXAMINADO");
        reexame.TryGetProperty("conclusao", out _).Should().BeFalse();
    }

    private async Task MudarArquivoAsync(Guid arquivo, SituacaoDoArquivoDoCandidato situacao, string? chave)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        int alterados = await banco.Set<ArquivoDaApresentacao>().Where(item => item.Id == arquivo)
            .ExecuteUpdateAsync(atualizacao => atualizacao.SetProperty(item => item.Situacao, situacao)
                .SetProperty(item => item.ChaveDefinitiva, chave));
        alterados.Should().Be(1);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement recusa = json.RootElement;
        recusa.GetProperty("code").GetString().Should().Be(JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado);
        recusa.TryGetProperty("pessoa", out _).Should().BeFalse();
        recusa.TryGetProperty("recursos", out _).Should().BeFalse();
        recusa.TryGetProperty("resultadoContestado", out _).Should().BeFalse();
    }

    private WebApplicationFactory<HostAssemblyMarker> ServidorComAlteracao(AlteracaoDuranteALeitura alteracao) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            ServiceDescriptor registro = servicos.Single(item => item.ServiceType == typeof(IReexamesDosRecursos));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IReexamesDosRecursos>(provedor => new ReexamesComAlteracao(
                (IReexamesDosRecursos)ActivatorUtilities.CreateInstance(provedor, registro.ImplementationType!), alteracao)));
        }));

    private sealed class AlteracaoDuranteALeitura(Func<Task> alterar)
    {
        private int _chamadas;

        internal int Chamadas => _chamadas;

        internal async Task AlterarAsync()
        {
            if (Interlocked.CompareExchange(ref _chamadas, 1, 0) == 0) { await alterar(); }
        }
    }

    private sealed class ReexamesComAlteracao(IReexamesDosRecursos original, AlteracaoDuranteALeitura alteracao) : IReexamesDosRecursos
    {
        public async Task<ReexamesDasVersoes> ListarDasVersoesAsync(
            IReadOnlyCollection<Guid> versaoDoRecursoIds, CancellationToken cancellationToken = default)
        {
            await alteracao.AlterarAsync();
            return await original.ListarDasVersoesAsync(versaoDoRecursoIds, cancellationToken);
        }

        public Task<CadastroRecebido> ObterCadastroDaRecusaAsync(Guid itemDoParecerId, CancellationToken cancellationToken = default) =>
            original.ObterCadastroDaRecusaAsync(itemDoParecerId, cancellationToken);

        public Task<ReexameDoRecurso?> ObterAsync(Guid bancaId, Guid recursoId, DateTimeOffset agora, CancellationToken cancellationToken = default) =>
            original.ObterAsync(bancaId, recursoId, agora, cancellationToken);

        public Task<PaginaDeReexames> ListarAsync(Guid processoSeletivoId, Guid bancaId, DateTimeOffset agora, PaginaPedida pagina,
            CancellationToken cancellationToken = default) => original.ListarAsync(processoSeletivoId, bancaId, agora, pagina, cancellationToken);

        public Task<int> ContarSemConclusaoNaBancaAsync(Guid bancaId, CancellationToken cancellationToken = default) =>
            original.ContarSemConclusaoNaBancaAsync(bancaId, cancellationToken);

        public Task<IReadOnlyList<ReexameDeDocumento>> ListarConclusoesAsync(
            Guid versaoDoRecursoId, Guid bancaId, CancellationToken cancellationToken = default) =>
            original.ListarConclusoesAsync(versaoDoRecursoId, bancaId, cancellationToken);

        public Task<IReadOnlyList<ItemDoParecer>> ListarRecusasAsync(
            IReadOnlyCollection<Guid> itemDoParecerIds, CancellationToken cancellationToken = default) =>
            original.ListarRecusasAsync(itemDoParecerIds, cancellationToken);

        public Task<IReadOnlyDictionary<Guid, int>> ContarPorConcluirAsync(
            IReadOnlyCollection<Guid> decisaoRecorridaIds, DateTimeOffset agora, CancellationToken cancellationToken = default) =>
            original.ContarPorConcluirAsync(decisaoRecorridaIds, agora, cancellationToken);

        public void Adicionar(IReadOnlyList<ReexameDeDocumento> conclusoes) => original.Adicionar(conclusoes);
    }

    private static void ConferirConclusao(JsonElement conclusao, JsonElement conteudo)
    {
        conclusao.GetProperty("resultado").GetString().Should().Be("NAO_ACEITO");
        conclusao.GetProperty("texto").GetString().Should().Be("O laudo fictício não traz a assinatura.");
        JsonElement motivo = conclusao.GetProperty("motivo");
        JsonElement motivoPublicado = conteudo.GetProperty("resultadoContestado").GetProperty("documentos")
            .EnumerateArray().Should().ContainSingle().Subject.GetProperty("motivo");
        motivo.GetProperty("codigo").GetString().Should().Be(motivoPublicado.GetProperty("codigo").GetString()).And.StartWith("TESTE_");
        motivo.GetProperty("descricao").GetString().Should().Be(motivoPublicado.GetProperty("nome").GetString()).And.Be("Motivo fictício");
        conclusao.EnumerateObject().Select(static propriedade => propriedade.Name)
            .Should().BeEquivalentTo("resultado", "motivo", "texto", "itensDoEdital");
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ApuracaoDaHomologacaoSobATravaTests(CascadingFixture fixture)
{
    private const string Edicao = ProcessoDoEnemPublicadoDeTeste.Edicao;
    private static readonly int EdicaoDoExame = int.Parse(Edicao, CultureInfo.InvariantCulture);
    private static readonly DateTimeOffset FimDasInscricoes = new(2026, 1, 31, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ApurarAsync_TravaDoProcessoRetida_GeracaoEsperaEAlteraAEvidenciaAposOCommit()
    {
        ProcessoDoEnemPublicadoDeTeste.Publicado processo = await ProcessoDoEnemPublicadoDeTeste.SemearEPublicarAsync(fixture, FimDasInscricoes);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        AlvoDaApuracao alvo = await PrepararAsync(escopo.ServiceProvider, banco, processo);
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        await escopo.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>().TravarAsync(processo.ProcessoId);
        IApuracaoDaHomologacao apuracao = escopo.ServiceProvider.GetRequiredService<IApuracaoDaHomologacao>();
        await ConferirAntesEDepoisAsync(banco, transacao, apuracao, alvo, processo);
    }

    private sealed record AlvoDaApuracao(OcorrenciaDoItemDoEdital Ocorrencia, int Versao, Guid Inscricao);

    private static async Task ConferirAsync(IDbContextTransaction transacao, IApuracaoDaHomologacao apuracao,
        AlvoDaApuracao alvo, Task<HttpResponseMessage> geracao, CancellationToken limite)
    {
        await ConferirApuracaoAntesAsync(apuracao, alvo.Ocorrencia, alvo.Versao, alvo.Inscricao, geracao, limite);
        await ConferirDepoisAsync(transacao, apuracao, alvo.Ocorrencia, alvo.Versao, alvo.Inscricao, geracao, limite);
    }

    private async Task ConferirAntesEDepoisAsync(UniPlusDbContext banco, IDbContextTransaction transacao,
        IApuracaoDaHomologacao apuracao, AlvoDaApuracao alvo, ProcessoDoEnemPublicadoDeTeste.Publicado processo)
    {
        using CancellationTokenSource limite = new(TimeSpan.FromSeconds(15));
        using HttpClient cliente = fixture.Factory.CreateClient();
        Task<HttpResponseMessage> geracao = GerarAsync(cliente, processo, limite.Token);
        try
        {
            await AguardarEsperaAsync(banco, ((NpgsqlConnection)banco.Database.GetDbConnection()).ProcessID, geracao, limite.Token);
            await ConferirAsync(transacao, apuracao, alvo, geracao, limite.Token);
        }
        finally
        {
            await EncerrarAsync(limite, transacao, geracao);
        }
    }

    private async Task EncerrarAsync(CancellationTokenSource limite, IDbContextTransaction transacao, Task<HttpResponseMessage> geracao)
    {
        limite.Cancel();
        await transacao.DisposeAsync();
        await EncerrarGeracaoAsync(geracao);
    }

    private static async Task ConferirDepoisAsync(IDbContextTransaction transacao, IApuracaoDaHomologacao apuracao,
        OcorrenciaDoItemDoEdital ocorrencia, int versao, Guid inscricao, Task<HttpResponseMessage> geracao, CancellationToken ct)
    {
        await transacao.CommitAsync(ct);
        await transacao.DisposeAsync();
        using HttpResponseMessage resposta = await geracao.WaitAsync(ct);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync(ct));
        (await ApurarAsync(apuracao, ocorrencia, versao, inscricao, ct)).Should().Be(EvidenciaDoRetornoDoInep.ConsultaIncompleta(EdicaoDoExame, 0, 1));
    }

    private static async Task ConferirApuracaoAntesAsync(IApuracaoDaHomologacao apuracao,
        OcorrenciaDoItemDoEdital ocorrencia, int versao, Guid inscricao, Task geracao, CancellationToken ct)
    {
        (await ApurarAsync(apuracao, ocorrencia, versao, inscricao, ct)).Should().Be(EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(EdicaoDoExame));
        geracao.IsCompleted.Should().BeFalse();
    }

    private async Task EncerrarGeracaoAsync(Task<HttpResponseMessage> geracao)
    {
        Task terminou = await Task.WhenAny(geracao, Task.Delay(TimeSpan.FromSeconds(10)));
        if (terminou != geracao)
        {
            fixture.MarcarComoInutilizavel();
            throw new TimeoutException("A geração do envio ao INEP não terminou depois de cancelada.");
        }

        if (geracao.IsCompletedSuccessfully) geracao.Result.Dispose();
        else if (!geracao.IsCanceled) geracao.Exception!.GetBaseException().Should().BeOfType<HttpRequestException>();
    }

    private static async Task<AlvoDaApuracao> PrepararAsync(IServiceProvider servicos, UniPlusDbContext banco,
        ProcessoDoEnemPublicadoDeTeste.Publicado processo)
    {
        int numero = await banco.CertamesDivulgados.Where(c => c.Id == processo.ProcessoId).Select(c => c.NumeroVersao).SingleAsync();
        VersaoConfiguracao versao = await banco.VersoesConfiguracao.SingleAsync(v => v.ProcessoSeletivoId == processo.ProcessoId && v.NumeroVersao == numero);
        Result<EnvelopeReidratado> configuracao = servicos.GetRequiredService<IRegistroCodecsEnvelope>().Reidratar(versao);
        configuracao.IsSuccess.Should().BeTrue(configuracao.Error?.Message);
        FaseCronograma fase = configuracao.Value!.Configuracao.Cronograma.CronogramaFases.Single(f => f.RegraDeHomologacao is not null);
        ProdutoDaFase produto = fase.Produtos.Single(p => p.AtoCodigo == fase.RegraDeHomologacao!.ResultadoAtoCodigo && p.Papel == PapelDaPublicacaoPrevista.Definitivo);
        OcorrenciaDoItemDoEdital ocorrencia = OcorrenciaDoItemDoEdital.Criar(processo.ProcessoId, IdentidadeDoItemDoEdital.DaFase(fase, produto).Chave, 1);
        Guid inscricao = await InscreverAsync(servicos, banco, processo, versao.Id);
        return new(ocorrencia, numero, inscricao);
    }

    private static Task<Guid> InscreverAsync(IServiceProvider servicos, UniPlusDbContext banco,
        ProcessoDoEnemPublicadoDeTeste.Publicado processo, Guid versaoId) =>
        InscricoesDoEnemDeTeste.NovaInscricaoAsync(banco, servicos.GetRequiredService<IUniPlusEncryptionService>(),
            servicos.GetRequiredService<IUniPlusBlindIndexService>(), new(processo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao)
            { VersaoFormularioId = versaoId, OfertaCursoId = processo.OfertaTecnologicaId, Nome = PersonasDeTeste.Candidatas[0].Nome });

    private static async Task<EvidenciaDoRetornoDoInep> ApurarAsync(IApuracaoDaHomologacao apuracao,
        OcorrenciaDoItemDoEdital ocorrencia, int versao, Guid inscricao, CancellationToken ct)
    {
        Result<PropostasDaHomologacao> resultado = await apuracao.ApurarAsync(ocorrencia, versao, [inscricao], FimDasInscricoes.AddDays(1), ct);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.VersaoApurada.Should().Be(versao);
        PropostaDaInscricao proposta = resultado.Value.Propostas.Should().ContainSingle().Which;
        proposta.InscricaoId.Should().Be(inscricao);
        return proposta.Alternativas.Single().Single().Evidencia;
    }

    private static async Task<HttpResponseMessage> GerarAsync(HttpClient cliente,
        ProcessoDoEnemPublicadoDeTeste.Publicado processo, CancellationToken ct)
    {
        string rota = $"/api/selecao/processos-seletivos/{processo.ProcessoId}/etapas/{processo.EtapaDoEnemId}/edicoes-do-enem/{Edicao}/envios-ao-inep";
        using HttpRequestMessage pedido = ApoioDaImportacaoDeNotasDeTeste.Requisicao(HttpMethod.Post, rota,
            JsonContent.Create(new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" }));
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return await cliente.SendAsync(pedido, ct);
    }

    private static async Task AguardarEsperaAsync(UniPlusDbContext banco, int pid, Task geracao, CancellationToken ct)
    {
        await using NpgsqlConnection observador = new(banco.Database.GetConnectionString());
        await observador.OpenAsync(ct);
        await using NpgsqlCommand consulta = new("SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE @pid = ANY(pg_blocking_pids(pid)))", observador);
        consulta.Parameters.AddWithValue("pid", pid);
        while ((await consulta.ExecuteScalarAsync(ct)) is not true)
        {
            geracao.IsCompleted.Should().BeFalse("a geração deve chegar à trava antes de terminar");
            await Task.Delay(20, ct);
        }
    }
}

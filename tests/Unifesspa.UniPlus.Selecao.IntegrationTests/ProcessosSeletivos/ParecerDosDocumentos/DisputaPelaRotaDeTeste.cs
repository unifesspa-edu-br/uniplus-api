namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

using Npgsql;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

/// <summary>Dois pedidos pela API que disputam o mesmo cadastro, na ordem em que começaram.</summary>
internal sealed record Disputa(HttpResponseMessage Primeira, HttpResponseMessage Segunda) : IDisposable
{
    public void Dispose()
    {
        Primeira.Dispose();
        Segunda.Dispose();
    }
}

/// <summary>Os pedidos pela API que esperam uma linha travada pelo teste, a publicação feita no meio e a leitura das recusas.</summary>
internal static class DisputaPelaRotaDeTeste
{
    // As sessões paradas pela informada, direta ou indiretamente.
    private const string SessoesParadas = """
        WITH RECURSIVE parados AS (
            SELECT pid FROM pg_stat_activity WHERE $1 = ANY(pg_blocking_pids(pid))
            UNION
            SELECT sessao.pid FROM pg_stat_activity sessao JOIN parados ON parados.pid = ANY(pg_blocking_pids(sessao.pid))
        )
        SELECT count(*) FROM parados
        """;

    // A linha do cadastro fica travada até os dois pedidos estarem parados: o primeiro nela, o segundo atrás do primeiro.
    internal static async Task<Disputa> DisputarAsync(CascadingFixture fixture, ParecerPelaRotaDeTeste cenario,
        CadastroParaParecer cadastro, Func<Task<HttpResponseMessage>> primeiro, Func<Task<HttpResponseMessage>> segundo)
    {
        await using MonolitoDbContext retida = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        await using IDbContextTransaction transacao = await retida.Database.BeginTransactionAsync();
        await new AvaliacoesDaConvocacaoRepository(retida, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = EsperaMaxima }))
            .TravarAsync(cadastro.AvaliacaoId, cenario.Leitura.Cenario.Banca.BancaId, CancellationToken.None);
        int bloqueador = PidDoBackend(retida);
        Task<HttpResponseMessage> primeira = primeiro();
        await AguardarParadosAsync(fixture, bloqueador, quantos: 1);
        Task<HttpResponseMessage> segunda = segundo();
        await AguardarParadosAsync(fixture, bloqueador, quantos: 2);
        await transacao.CommitAsync();
        return new(await primeira.WaitAsync(EsperaMaxima), await segunda.WaitAsync(EsperaMaxima));
    }

    // A avaliação fica travada: o pedido, que já leu o cadastro, só grava depois que a outra operação termina.
    internal static async Task<HttpResponseMessage> ComOCadastroRetidoAsync(CascadingFixture fixture, Guid bancaId, Guid avaliacaoId,
        Func<Task<HttpResponseMessage>> pedido, Func<Task> enquantoEspera)
    {
        await using MonolitoDbContext retida = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        await using IDbContextTransaction transacao = await retida.Database.BeginTransactionAsync();
        await new AvaliacoesDaConvocacaoRepository(retida, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = EsperaMaxima }))
            .TravarAsync(avaliacaoId, bancaId, CancellationToken.None);
        Task<HttpResponseMessage> emEspera = pedido();
        await SessaoEsperandoBloqueio.AguardarBloqueadaPorAsync(fixture.Factory.Services, PidDoBackend(retida), "FOR NO KEY UPDATE OF avaliacao");
        await enquantoEspera();
        emEspera.IsCompleted.Should().BeFalse();
        await transacao.CommitAsync();
        return await emEspera.WaitAsync(EsperaMaxima);
    }

    // A publicação trava o processo para escrita; o pedido, que já leu o cadastro, espera por ela.
    internal static async Task<HttpResponseMessage> DuranteUmaPublicacaoAsync(
        CascadingFixture fixture, Guid processoId, Func<Task<HttpResponseMessage>> pedido)
    {
        await using MonolitoDbContext publicacao = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        await using IDbContextTransaction transacao = await publicacao.Database.BeginTransactionAsync();
        await ProcessoSeletivoRepositoryDeTeste.Criar(publicacao).TravarAsync(processoId);
        await IncluirResultadoSemChamadaAsync(publicacao, processoId);
        int bloqueador = PidDoBackend(publicacao);
        Task<HttpResponseMessage> emEspera = pedido();
        await AguardarParadosAsync(fixture, bloqueador, quantos: 1);
        await transacao.CommitAsync();
        return await emEspera.WaitAsync(EsperaMaxima);
    }

    internal static async Task PublicarSemChamadaAsync(CascadingFixture fixture, Guid processoId)
    {
        await using MonolitoDbContext publicacao = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        await IncluirResultadoSemChamadaAsync(publicacao, processoId);
    }

    internal static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode situacao, string codigo)
    {
        resposta.StatusCode.Should().Be(situacao, await resposta.Content.ReadAsStringAsync());
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be(codigo);
    }

    internal static async Task<string?[]> CodigosAsync(HttpResponseMessage resposta)
    {
        JsonElement problema = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        return [.. problema.GetProperty("errors").EnumerateArray().Select(static erro => erro.GetProperty("code").GetString())];
    }

    // Os pedidos HTTP usam conexões que o teste não conhece: contam-se as sessões paradas pela do teste, direta ou indiretamente.
    internal static async Task AguardarParadosAsync(CascadingFixture fixture, int bloqueador, int quantos)
    {
        using CancellationTokenSource limite = new(EsperaMaxima);
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync(limite.Token);
        await using NpgsqlCommand consulta = new(SessoesParadas, conexao);
        consulta.Parameters.Add(new NpgsqlParameter<int> { TypedValue = bloqueador });
        while ((long)(await consulta.ExecuteScalarAsync(limite.Token))! < quantos)
        {
            await Task.Delay(25, limite.Token);
        }
    }

    // O item de resultado da fase, publicado sem chamada.
    internal static async Task IncluirResultadoSemChamadaAsync(UniPlusDbContext banco, Guid processoId)
    {
        FaseCronograma fase = await banco.Set<FaseCronograma>().Include(item => item.Produtos)
            .SingleAsync(item => item.ProcessoSeletivoId == processoId);
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.DaFase(fase, fase.Produtos.First(static produto => produto.Papel is not null));
        await IncluirResultadoSemChamadaAsync(banco, processoId, item);
    }

    /// <summary>O resultado do item informado, publicado sem chamada.</summary>
    internal static async Task IncluirResultadoSemChamadaAsync(UniPlusDbContext banco, Guid processoId, IdentidadeDoItemDoEdital item)
    {
        Guid documento = IncluirDocumentoDoAto(banco, processoId);
        AtoDoProcesso ato = AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(Guid.CreateVersion7(), processoId, item.AtoCodigo, "Resultado", Numero: null,
                new DateOnly(2025, 12, 1), "Diretoria", "ceps", IdentificadoresDeTeste.NovoValor(), documento, [],
                PublicacaoDoItemDoEdital.Original(item, PublicacaoDoItemDoEdital.PrimeiroCiclo, contexto: null)),
            TimeProvider.System.GetUtcNow()).Value!;
        await new AtoDoProcessoRepository(banco).AdicionarAsync(ato);
        await banco.SaveChangesAsync();
    }

    private static Guid IncluirDocumentoDoAto(UniPlusDbContext banco, Guid processoId)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processoId, FinalidadeDoDocumento.DocumentoDeAto,
            "resultado.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), TimeProvider.System)
            .IsSuccess.Should().BeTrue();
        banco.Add(documento);
        return documento.Id;
    }
}

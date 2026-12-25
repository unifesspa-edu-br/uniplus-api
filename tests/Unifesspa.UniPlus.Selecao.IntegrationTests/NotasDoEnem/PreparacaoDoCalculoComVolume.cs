namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Globalization;
using System.Net;

using ApuracaoDaHomologacao;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>
/// Um processo publicado com cotas em 40 cursos e muitas inscrições fictícias, gravadas direto no banco, as notas das duas edições
/// do ENEM importadas pela API e a conta que calcula.
/// </summary>
internal static class PreparacaoDoCalculoComVolume
{
    private const int InscricoesPorGravacao = 500;

    internal static async Task<Cenario> PrepararAsync(CascadingFixture fixture, string conta, int quantidade)
    {
        Guid[] ofertas = [.. Enumerable.Range(0, InscritosComCotasDeTeste.Cursos).Select(static _ => Guid.CreateVersion7())];
        Publicado publicado = await SemearEPublicarComCotasAsync(fixture, ofertas);
        Guid[] inscricoes = await InscreverAsync(fixture, publicado, ofertas, quantidade);
        await ConcederCalculoAsync(fixture, conta);
        Cenario cenario = new(publicado, inscricoes.Index().ToDictionary(static par => par.Index, static par => par.Item), fixture,
            criarCliente: () => SemPrazo(fixture.Factory));
        await ImportarNotasAsync(cenario, fixture);
        return cenario;
    }

    // O prazo padrão do cliente de teste, de 100 segundos, cancelaria o pedido demorado antes de ele ser medido.
    internal static HttpClient SemPrazo(WebApplicationFactory<HostAssemblyMarker> host)
    {
        HttpClient cliente = host.CreateClient();
        cliente.Timeout = Timeout.InfiniteTimeSpan;
        return cliente;
    }

    private static async Task<Guid[]> InscreverAsync(CascadingFixture fixture, Publicado publicado, Guid[] ofertas, int quantidade)
    {
        Guid versao = await new ApoioDoCalculoPelaRota(fixture).NoBancoAsync(db => db.VersoesConfiguracao
            .Where(v => v.ProcessoSeletivoId == publicado.ProcessoId).Select(static v => v.Id).SingleAsync());
        List<Guid> inscricoes = [];
        foreach (int[] grupo in Enumerable.Range(0, quantidade).Chunk(InscricoesPorGravacao))
            inscricoes.AddRange(await InscreverGrupoAsync(fixture, ordem => Dados(publicado, versao, ofertas, ordem), grupo));
        Guid[] ids = [.. inscricoes];
        string[][] modalidades = [.. Enumerable.Range(0, quantidade).Select(InscritosComCotasDeTeste.Modalidades)];
        await new ApoioDoCalculoPelaRota(fixture).NoBancoAsync(async db => { await ComprovanteDeTeste.InserirAsync(db, ids, modalidades); return ids.Length; });
        return ids;
    }

    private static async Task<List<Guid>> InscreverGrupoAsync(CascadingFixture fixture, Func<int, DadosDaInscricaoDoEnem> dados, int[] ordens)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IUniPlusEncryptionService cifra = escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>();
        IUniPlusBlindIndexService indice = escopo.ServiceProvider.GetRequiredService<IUniPlusBlindIndexService>();
        List<Guid> ids = [];
        foreach (int ordem in ordens)
            ids.Add(await InscricoesDoEnemDeTeste.AcrescentarInscricaoAsync(db, cifra, indice, dados(ordem)));
        await db.SaveChangesAsync();
        return ids;
    }

    // Uma opção de curso só, a que o cálculo sabe preencher, e as duas edições do ENEM.
    private static DadosDaInscricaoDoEnem Dados(Publicado publicado, Guid versao, Guid[] ofertas, int ordem)
    {
        PersonasDeTeste.PessoaFicticia pessoa = PersonasDeTeste.Candidatas[0] with { Cpf = Cpf(ordem) };
        return new(publicado.ProcessoId, pessoa, SituacaoInscricao.Enviada, Edicao)
        {
            OutraEdicao = InscritosComCotasDeTeste.Edicoes[1],
            OfertaCursoId = ofertas[ordem % ofertas.Length],
            VersaoFormularioId = versao,
            Nome = pessoa.Nome,
            Nascimento = InscritosComCotasDeTeste.Nascimento(ordem),
        };
    }

    private static string Cpf(int ordem) => DownloadDaParteDoEnvioAoInepEndpointTests.CpfFicticioInvalido(ordem);

    private static async Task ConcederCalculoAsync(CascadingFixture fixture, string conta)
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, conta);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, conta, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.ClassificacaoCalcular.Codigo, PermissaoSelecao.ClassificacaoConsultar.Codigo);
    }

    // Cada parte do envio volta num arquivo de retorno com os CPFs dela, como o INEP devolve. A parte vem na ordem dos CPFs: as
    // notas saem da posição que a pessoa tem na lista de inscrições.
    private static async Task ImportarNotasAsync(Cenario cenario, CascadingFixture fixture)
    {
        using HttpClient cliente = SemPrazo(fixture.Factory);
        Dictionary<string, int> ordens = Enumerable.Range(0, cenario.Inscricoes.Count).ToDictionary(Cpf, StringComparer.Ordinal);
        foreach (string edicao in InscritosComCotasDeTeste.Edicoes)
            await ImportarEdicaoAsync(cliente, cenario, edicao, ordens);
    }

    private static async Task ImportarEdicaoAsync(HttpClient cliente, Cenario cenario, string edicao, Dictionary<string, int> ordens)
    {
        string envio = (await cenario.EnvioDaEdicaoAsync(edicao)).ToString();
        int partes = (ordens.Count + GeracaoDeEnvioAoInep.LimiteDeInscricoesPorParte - 1) / GeracaoDeEnvioAoInep.LimiteDeInscricoesPorParte;
        int linhas = 0;
        for (int parte = 1; parte <= partes; parte++)
            linhas += await ImportarParteAsync(cliente, cenario, (edicao, envio, parte), ordens);
        linhas.Should().Be(ordens.Count, "o envio de cada edição leva todas as inscrições");
    }

    private static async Task<int> ImportarParteAsync(HttpClient cliente, Cenario cenario, (string Edicao, string Envio, int Numero) parte,
        Dictionary<string, int> ordens)
    {
        string[] cpfs = await BaixarParteAsync(cliente, cenario.BaseDaEdicao(parte.Edicao), parte.Envio, parte.Numero);
        byte[] arquivo = ArquivoDoInepSintetico.Bytes(cpfs.Select(cpf => InscritosComCotasDeTeste.LinhaDoRetorno(cpf, ordens[cpf], parte.Edicao)));
        using MultipartFormDataContent formulario = await FormularioAsync(cenario, arquivo, envioId: parte.Envio,
            numeroDaParte: parte.Numero.ToString(CultureInfo.InvariantCulture));
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, cenario.BaseDaEdicao(parte.Edicao), formulario);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return cpfs.Length;
    }

    private static async Task<string[]> BaixarParteAsync(HttpClient cliente, string baseDaEdicao, string envio, int parte)
    {
        string rota = baseDaEdicao.Replace("/lotes-de-notas", $"/envios-ao-inep/{envio}/partes/{parte}/arquivo", StringComparison.Ordinal);
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, rota);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadAsStringAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}

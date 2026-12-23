namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>
/// O pedido de cálculo pela rota, com o Postgres e a autorização reais: o envio ao INEP e a importação do arquivo de retorno também são os
/// da API, na configuração de <see cref="HostComCalculoDeTeste"/>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class CalcularClassificacaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Marlene = "marlene.calculo";
    private readonly WebApplicationFactory<HostAssemblyMarker> _host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact(DisplayName = "O primeiro pedido grava o cálculo e responde os totais; repetido sem mudança, devolve o mesmo sem gravar outro")]
    public async Task Calcular_SemMudanca_DevolveOExistente()
    {
        Cenario cenario = await PrepararComNotasAsync();

        JsonElement primeiro = await CorpoAsync(await PedirAsync(cenario), HttpStatusCode.Created);
        JsonElement repetido = await CorpoAsync(await PedirAsync(cenario), HttpStatusCode.OK);

        repetido.GetRawText().Should().Be(primeiro.GetRawText());
        primeiro.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("CONCLUIDO");
        primeiro.GetProperty("totais").GetRawText().Should().Be(
            """{"inscricoes":2,"comVaga":2,"emListaDeEspera":0,"eliminadas":0,"vagasSemCandidato":78,"vagasSemDecisao":0,"cursosInterrompidosPorEmpate":0}""");
        CalculoDaClassificacao gravado = (await GravadosAsync(cenario)).Should().ContainSingle().Which;
        (gravado.Id, gravado.NumeroDoCalculo, gravado.CalculadoPorConta).Should().Be((primeiro.GetProperty("id").GetGuid(), 1, Marlene));
        gravado.Inscricoes.Select(static inscricao => inscricao.InscricaoId).Should().BeEquivalentTo(cenario.Inscricoes.Values);
    }

    [Fact(DisplayName = "Quando o que o cálculo lê muda, o pedido grava outro cálculo, mesmo que volte ao valor de um anterior")]
    public async Task Calcular_EntradaMudou_GravaOutro()
    {
        Cenario cenario = await PrepararComNotasAsync();
        await CorpoAsync(await PedirAsync(cenario), HttpStatusCode.Created);
        string original = await RenumerarAsync(cenario.Inscricoes[0], "UNI-99999999");
        await CorpoAsync(await PedirAsync(cenario), HttpStatusCode.Created);
        await RenumerarAsync(cenario.Inscricoes[0], original);

        JsonElement terceiro = await CorpoAsync(await PedirAsync(cenario), HttpStatusCode.Created);

        terceiro.GetProperty("numeroDoCalculo").GetInt32().Should().Be(3);
        List<CalculoDaClassificacao> gravados = await GravadosAsync(cenario);
        gravados.Select(static calculo => calculo.NumeroDoCalculo).Should().Equal(1, 2, 3);
        gravados[2].ResumoDasEntradas.Should().Be(gravados[0].ResumoDasEntradas).And.NotBe(gravados[1].ResumoDasEntradas);
    }

    [Fact(DisplayName = "Com pendência, nada é gravado, e a recusa diz a causa, o curso e a quantidade, sem o número da inscrição")]
    public async Task Calcular_ComPendencia_NaoGrava()
    {
        Cenario cenario = await PrepararAsync();

        string recusa = (await CorpoAsync(await PedirAsync(cenario), HttpStatusCode.UnprocessableEntity)).GetRawText();

        recusa.Should().Contain("uniplus.selecao.notas_do_enem.consulta_do_inep_incompleta").And.Contain("2 inscri").And.NotContain("UNI-");
        (await GravadosAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Dois pedidos ao mesmo tempo gravam um cálculo só")]
    public async Task Calcular_Simultaneos_GravaUm()
    {
        Cenario cenario = await PrepararComNotasAsync();

        HttpResponseMessage[] respostas = await Task.WhenAll(PedirAsync(cenario), PedirAsync(cenario));

        HttpStatusCode[] situacoes = [.. respostas.Select(static resposta => resposta.StatusCode)];
        foreach (HttpResponseMessage resposta in respostas) resposta.Dispose();
        situacoes.Should().ContainSingle(static situacao => situacao == HttpStatusCode.Created);
        situacoes.Should().OnlyContain(static situacao => situacao == HttpStatusCode.Created || situacao == HttpStatusCode.OK || situacao == HttpStatusCode.ServiceUnavailable);
        (await GravadosAsync(cenario)).Should().ContainSingle();
    }

    [Fact(DisplayName = "A mesma chave de repetição devolve a resposta do primeiro pedido, mesmo que os dados tenham mudado depois")]
    public async Task Calcular_MesmaChave_MesmaResposta()
    {
        Cenario cenario = await PrepararComNotasAsync();
        string chave = Guid.NewGuid().ToString();
        JsonElement primeiro = await CorpoAsync(await PedirAsync(cenario, chave: chave), HttpStatusCode.Created);
        await RenumerarAsync(cenario.Inscricoes[0], "UNI-99999998");

        JsonElement repetido = await CorpoAsync(await PedirAsync(cenario, chave: chave), HttpStatusCode.Created);

        repetido.GetRawText().Should().Be(primeiro.GetRawText());
        (await GravadosAsync(cenario)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Quem só pode consultar a classificação não a calcula")]
    public async Task Calcular_SoComConsulta_NaoEncontrado()
    {
        Cenario cenario = await PrepararAsync(PermissaoSelecao.ClassificacaoConsultar);

        using HttpResponseMessage resposta = await PedirAsync(cenario);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "O dado calculado que faltava às inscrições é gravado junto do cálculo")]
    public async Task Calcular_ComDadoCalculado_GravaNasInscricoes()
    {
        Cenario cenario = await PrepararComNotasAsync(desempataPorIdoso: true);

        await CorpoAsync(await PedirAsync(cenario), HttpStatusCode.Created);

        (await FaixasEtariasAsync(cenario)).Should().Be(2);
        (await RevisoesAsync(cenario)).Values.Should().Equal(2, 2);
    }

    [Fact(DisplayName = "Se uma inscrição muda durante o cálculo, nada fica gravado, nem na outra inscrição")]
    public async Task Calcular_InscricaoMudaNoMeio_DesfazTudo()
    {
        Cenario cenario = await PrepararComNotasAsync(desempataPorIdoso: true);
        Guid alterada = cenario.Inscricoes.Values.Max();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, _ => AvancarRevisaoAsync(alterada));

        string recusa = (await CorpoAsync(await PedirAsync(cenario, host), HttpStatusCode.Conflict)).GetRawText();

        recusa.Should().Contain("uniplus.concorrencia.conflito");
        (await GravadosAsync(cenario)).Should().BeEmpty();
        (await FaixasEtariasAsync(cenario)).Should().Be(0);
        (await RevisoesAsync(cenario)).Should().BeEquivalentTo(cenario.Inscricoes.Values.ToDictionary(static id => id, id => id == alterada ? 2 : 1));
    }

    private async Task<Cenario> PrepararComNotasAsync(bool desempataPorIdoso = false)
    {
        Cenario cenario = await PrepararAsync(desempataPorIdoso: desempataPorIdoso);
        using HttpClient cliente = fixture.Factory.CreateClient();
        byte[] arquivo = ArquivoDoInepSintetico.Bytes([
            ArquivoDoInepSintetico.Linha(Pessoas[0], 1), ArquivoDoInepSintetico.Linha(Pessoas[1], 2, ["500", "510", "520", "530", "540"])]);
        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario, arquivo);
        importacao.StatusCode.Should().Be(HttpStatusCode.Created, await importacao.Content.ReadAsStringAsync());
        return cenario;
    }

    private async Task<Cenario> PrepararAsync(PermissaoSelecao permissao = PermissaoSelecao.ClassificacaoCalcular, bool desempataPorIdoso = false)
    {
        Publicado publicado = await SemearEPublicarAsync(fixture, desempataPorIdoso: desempataPorIdoso);
        Dictionary<int, Guid> inscricoes = await ImportacaoDeNotasDeTeste.InscreverAsync(fixture, publicado, [0, 1], semSegundaOpcao: [0, 1]);
        foreach (Guid inscricao in inscricoes.Values) await CompletarAsync(publicado, inscricao);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, permissao.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, Marlene, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Cga.OrigemId));
        return new(publicado, inscricoes, fixture);
    }

    // A inscrição semeada pela importação não tem nascimento nem comprovante, e é dele que a classificação lê as modalidades.
    private async Task CompletarAsync(Publicado publicado, Guid inscricao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoRecord gravada = await db.Inscricoes.AsNoTracking().SingleAsync(i => i.Id == inscricao);
        db.RespostasDaInscricao.Add(Nascimento(inscricao, await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricao).Select(static p => p.Id).SingleAsync()));
        db.ComprovantesInscricao.Add(ComprovanteInscricao.Emitir(inscricao, gravada.NumeroInscricao!, gravada.CreatedAt,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(publicado.OfertaTecnologicaId, null), new Dictionary<string, JsonElement>(),
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            new Dictionary<string, JsonElement>(), [], ModalidadesDoEnvio.DoComprovante([new("AC", "Ampla concorrência", 1)], null)));
        await db.SaveChangesAsync();
    }

    private static RespostaDaInscricaoRecord Nascimento(Guid inscricao, Guid preenchimento) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao,
        PreenchimentoId = preenchimento,
        DadoCodigo = "DATA_NASCIMENTO",
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Data,
        ValorData = new DateOnly(2001, 2, 3),
    };

    private async Task<HttpResponseMessage> PedirAsync(Cenario cenario, WebApplicationFactory<HostAssemblyMarker>? host = null, string? chave = null)
    {
        using HttpClient cliente = (host ?? _host).CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(
            $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/produtos-previstos/{HostComCalculoDeTeste.Resultado.Id}/calculos-da-classificacao", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Marlene);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        return await cliente.SendAsync(pedido);
    }

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        using (resposta)
        {
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(esperado, corpo);
            using JsonDocument json = JsonDocument.Parse(corpo);
            return json.RootElement.Clone();
        }
    }

    private async Task<T> NoBancoAsync<T>(Func<UniPlusDbContext, Task<T>> ler)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await ler(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>());
    }

    private Task<List<CalculoDaClassificacao>> GravadosAsync(Cenario cenario) => NoBancoAsync(db => db.CalculosDaClassificacao.AsNoTracking()
        .Include(static calculo => calculo.Inscricoes).Where(calculo => calculo.ProcessoSeletivoId == cenario.Processo.ProcessoId)
        .OrderBy(static calculo => calculo.NumeroDoCalculo).ToListAsync());

    private Task<int> FaixasEtariasAsync(Cenario cenario) => NoBancoAsync(db => db.RespostasDaInscricao
        .CountAsync(resposta => cenario.Inscricoes.Values.Contains(resposta.InscricaoId) && resposta.DadoCodigo == "FAIXA_ETARIA"));

    private Task<Dictionary<Guid, int>> RevisoesAsync(Cenario cenario) => NoBancoAsync(db => db.Inscricoes
        .Where(inscricao => cenario.Inscricoes.Values.Contains(inscricao.Id)).ToDictionaryAsync(static inscricao => inscricao.Id, static inscricao => inscricao.Revisao));

    private Task<int> AvancarRevisaoAsync(Guid id) => NoBancoAsync(db => db.Inscricoes.Where(inscricao => inscricao.Id == id)
        .ExecuteUpdateAsync(static s => s.SetProperty(static inscricao => inscricao.Revisao, static inscricao => inscricao.Revisao + 1)));

    private Task<string> RenumerarAsync(Guid id, string numero) => NoBancoAsync(async db =>
    {
        string anterior = await db.Inscricoes.Where(inscricao => inscricao.Id == id).Select(static inscricao => inscricao.NumeroInscricao!).SingleAsync();
        await db.Inscricoes.Where(inscricao => inscricao.Id == id).ExecuteUpdateAsync(s => s.SetProperty(static inscricao => inscricao.NumeroInscricao, numero));
        return anterior;
    });
}

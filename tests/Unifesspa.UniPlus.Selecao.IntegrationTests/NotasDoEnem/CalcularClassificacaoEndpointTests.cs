namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>
/// O pedido de cálculo pela rota, com o Postgres e a autorização reais: o envio ao INEP e a importação do arquivo de retorno também são os
/// da API, na configuração de <see cref="HostComCalculoDeTeste"/>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class CalcularClassificacaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly WebApplicationFactory<HostAssemblyMarker> _host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact(DisplayName = "O primeiro pedido grava o cálculo e responde os totais; repetido sem mudança, devolve o mesmo sem gravar outro")]
    public async Task Calcular_SemMudanca_DevolveOExistente()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();

        JsonElement primeiro = await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);
        JsonElement repetido = await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.OK);

        repetido.GetRawText().Should().Be(primeiro.GetRawText());
        primeiro.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("CONCLUIDO");
        primeiro.GetProperty("totais").GetRawText().Should().Be(
            """{"inscricoes":2,"comVaga":2,"emListaDeEspera":0,"eliminadas":0,"vagasSemCandidato":78,"vagasSemDecisao":0,"cursosInterrompidosPorEmpate":0}""");
        CalculoDaClassificacao gravado = (await _apoio.GravadosAsync(cenario)).Should().ContainSingle().Which;
        (gravado.Id, gravado.NumeroDoCalculo, gravado.CalculadoPorConta).Should().Be((primeiro.GetProperty("id").GetGuid(), 1, Marlene));
        gravado.Inscricoes.Select(static inscricao => inscricao.InscricaoId).Should().BeEquivalentTo(cenario.Inscricoes.Values);
    }

    [Fact(DisplayName = "Quando o que o cálculo lê muda, o pedido grava outro cálculo, mesmo que volte ao valor de um anterior")]
    public async Task Calcular_EntradaMudou_GravaOutro()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);
        string original = await RenumerarAsync(cenario.Inscricoes[0], "UNI-99999999");
        await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);
        await RenumerarAsync(cenario.Inscricoes[0], original);

        JsonElement terceiro = await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);

        terceiro.GetProperty("numeroDoCalculo").GetInt32().Should().Be(3);
        List<CalculoDaClassificacao> gravados = await _apoio.GravadosAsync(cenario);
        gravados.Select(static calculo => calculo.NumeroDoCalculo).Should().Equal(1, 2, 3);
        gravados[2].ResumoDasEntradas.Should().Be(gravados[0].ResumoDasEntradas).And.NotBe(gravados[1].ResumoDasEntradas);
    }

    [Fact(DisplayName = "Com pendência, nada é gravado, e a recusa diz a causa, o curso e a quantidade, sem o número da inscrição")]
    public async Task Calcular_ComPendencia_NaoGrava()
    {
        Cenario cenario = await _apoio.PrepararAsync();

        string recusa = (await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.UnprocessableEntity)).GetRawText();

        recusa.Should().Contain("uniplus.selecao.notas_do_enem.consulta_do_inep_incompleta").And.Contain("2 inscri").And.NotContain("UNI-");
        (await _apoio.GravadosAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Com todas as linhas do INEP de uma inscrição eliminadas, o cálculo é recusado por essa causa, e nada é gravado")]
    public async Task Calcular_LinhasDoInepEliminadas_NaoGrava()
    {
        Cenario cenario = await _apoio.PrepararComLinhasDoInepEliminadasAsync();

        string recusa = (await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.UnprocessableEntity)).GetRawText();

        recusa.Should().Contain("uniplus.selecao.notas_do_enem.linhas_do_inep_eliminadas").And.NotContain("UNI-");
        (await _apoio.GravadosAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Dois pedidos ao mesmo tempo gravam um cálculo só")]
    public async Task Calcular_Simultaneos_GravaUm()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();

        HttpResponseMessage[] respostas = await Task.WhenAll(PedirAsync(_host, cenario), PedirAsync(_host, cenario));

        HttpStatusCode[] situacoes = [.. respostas.Select(static resposta => resposta.StatusCode)];
        foreach (HttpResponseMessage resposta in respostas) resposta.Dispose();
        situacoes.Should().ContainSingle(static situacao => situacao == HttpStatusCode.Created);
        situacoes.Should().OnlyContain(static situacao => situacao == HttpStatusCode.Created || situacao == HttpStatusCode.OK || situacao == HttpStatusCode.ServiceUnavailable);
        (await _apoio.GravadosAsync(cenario)).Should().ContainSingle();
    }

    [Fact(DisplayName = "A mesma chave de repetição devolve a resposta do primeiro pedido, mesmo que os dados tenham mudado depois")]
    public async Task Calcular_MesmaChave_MesmaResposta()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        string chave = Guid.NewGuid().ToString();
        JsonElement primeiro = await CorpoAsync(await PedirAsync(_host, cenario, chave), HttpStatusCode.Created);
        await RenumerarAsync(cenario.Inscricoes[0], "UNI-99999998");

        JsonElement repetido = await CorpoAsync(await PedirAsync(_host, cenario, chave), HttpStatusCode.Created);

        repetido.GetRawText().Should().Be(primeiro.GetRawText());
        (await _apoio.GravadosAsync(cenario)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Quem só pode consultar a classificação não a calcula")]
    public async Task Calcular_SoComConsulta_NaoEncontrado()
    {
        Cenario cenario = await _apoio.PrepararAsync(PermissaoSelecao.ClassificacaoConsultar);

        using HttpResponseMessage resposta = await PedirAsync(_host, cenario);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "O dado calculado que faltava às inscrições é gravado junto do cálculo")]
    public async Task Calcular_ComDadoCalculado_GravaNasInscricoes()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(desempataPorIdoso: true);

        await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.Created);

        (await _apoio.FaixasEtariasAsync(cenario)).Should().Be(2);
        (await _apoio.RevisoesAsync(cenario)).Values.Should().Equal(2, 2);
    }

    [Theory(DisplayName = "Se uma inscrição muda durante o cálculo, nada fica gravado, a resposta manda repetir, e o pedido repetido, com a mesma chave ou outra, calcula")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Calcular_InscricaoMudaNoMeio_DesfazTudoEPodeSerRepetido(bool mesmaChave)
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(desempataPorIdoso: true);
        Guid alterada = cenario.Inscricoes.Values.Max();
        string chave = Guid.NewGuid().ToString();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, _ => _apoio.AvancarRevisaoSemEsperarAsync(alterada));

        DeveMandarRepetir(await CorpoAsync(await PedirAsync(host, cenario, chave), HttpStatusCode.Conflict));
        await NadaDeveTerFicadoAsync(cenario, alterada);

        JsonElement repetido = await CorpoAsync(await PedirAsync(_host, cenario, mesmaChave ? chave : null), HttpStatusCode.Created);

        repetido.GetProperty("numeroDoCalculo").GetInt32().Should().Be(1);
        (await _apoio.RevisoesAsync(cenario)).Should().BeEquivalentTo(cenario.Inscricoes.Values.ToDictionary(static id => id, id => id == alterada ? 3 : 2));
    }

    [Fact(DisplayName = "Uma inscrição pode mudar enquanto o cálculo é salvo, sem esperar por ele, e o cálculo é desfeito por inteiro")]
    public async Task Calcular_InscricaoMudaDuranteOSalvamento_NaoEsperaEDesfazTudo()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(desempataPorIdoso: true);
        Guid alterada = cenario.Inscricoes.Values.Max();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(
            fixture, umaOpcao: true, antesDeAvancarAsRevisoes: () => _apoio.AvancarRevisaoSemEsperarAsync(alterada));

        DeveMandarRepetir(await CorpoAsync(await PedirAsync(host, cenario), HttpStatusCode.Conflict));

        await NadaDeveTerFicadoAsync(cenario, alterada);
    }

    private static void DeveMandarRepetir(JsonElement recusa)
    {
        recusa.GetProperty("code").GetString().Should().Be("uniplus.concorrencia.conflito");
        recusa.GetProperty("detail").GetString().Should().Be("Uma inscrição mudou enquanto a classificação era calculada, e nada foi gravado. Repita a operação.");
    }

    private async Task NadaDeveTerFicadoAsync(Cenario cenario, Guid alterada)
    {
        (await _apoio.GravadosAsync(cenario)).Should().BeEmpty();
        (await _apoio.FaixasEtariasAsync(cenario)).Should().Be(0);
        (await _apoio.RevisoesAsync(cenario)).Should().BeEquivalentTo(cenario.Inscricoes.Values.ToDictionary(static id => id, id => id == alterada ? 2 : 1));
    }

    private Task<string> RenumerarAsync(Guid id, string numero) => _apoio.NoBancoAsync(async db =>
    {
        string anterior = await db.Inscricoes.Where(inscricao => inscricao.Id == id).Select(static inscricao => inscricao.NumeroInscricao!).SingleAsync();
        await db.Inscricoes.Where(inscricao => inscricao.Id == id).ExecuteUpdateAsync(s => s.SetProperty(static inscricao => inscricao.NumeroInscricao, numero));
        return anterior;
    });
}

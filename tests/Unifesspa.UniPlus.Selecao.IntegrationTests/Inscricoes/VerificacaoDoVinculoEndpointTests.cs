namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// A verificação do vínculo ativo de graduação pela borda, o que o formulário mostra dela e o que ela decide no envio. Pessoas
/// fictícias, e o sistema acadêmico é o de teste.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class VerificacaoDoVinculoEndpointTests(CascadingFixture fixture)
{
    private const string NaoVerificado = "uniplus.selecao.preenchimento_da_convocacao.vinculo_nao_verificado";

    private readonly SistemaAcademicoDeTeste _academico = new();

    [Fact(DisplayName = "Pendente, o envio é recusado; verificado que não há vínculo, o envio é aceito com o ETag de antes")]
    public async Task Verificar_SemVinculo_LiberaOEnvio()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Verificar_SemVinculo_LiberaOEnvio));
        Guid convocacao = await ConvocarAsync(candidata);
        string etag = await ETagAsync(candidata, convocacao);
        Conferir(await NoFormularioAsync(candidata, convocacao), "PENDENTE", respondida: false, podeVerificar: true);
        await ConferirRecusasAsync(candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, etag),
            HttpStatusCode.UnprocessableEntity, (null, NaoVerificado));

        _academico.PossuiVinculo = false;
        Conferir(await VerificarAsync(candidata, convocacao), "SEM_VINCULO", respondida: true, podeVerificar: false);

        (await ETagAsync(candidata, convocacao)).Should().Be(etag);
        await EnviarAceitoAsync(candidata, convocacao, etag);
        await ConferirNoComprovanteAsync(candidata, convocacao, 1, ("SEM_VINCULO", "Sem vínculo", true));
    }

    [Fact(DisplayName = "O comprovante mostra a resposta que o envio usou: a guardada depois só aparece no seguinte, ainda que o instante dela seja anterior")]
    public async Task Obter_RespostaEntreDoisEnvios_CadaComprovanteComAQueUsou()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture,
            MontarComDocumentoDeQuemTemVinculo(nameof(Obter_RespostaEntreDoisEnvios_CadaComprovanteComAQueUsou), obrigatorio: false), vinculo: _academico);
        Guid convocacao = await ConvocarAsync(candidata);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        await GuardarAsync(candidata, new(FaseDaChamada, 1), possui: true, FimDoEnvio.AddYears(-1));
        candidata.IrPara(FimDoEnvio.AddDays(-1));
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        await ConferirNoComprovanteAsync(candidata, convocacao, 1, ("PENDENTE", "Não verificado até o envio", false));
        await ConferirNoComprovanteAsync(candidata, convocacao, 2, ("COM_VINCULO", "Com vínculo", true));
    }

    [Fact(DisplayName = "Verificado que há vínculo, o documento passa a ser exigido, e pedir de novo não consulta outra vez")]
    public async Task Verificar_ComVinculo_ExigeODocumentoEConsultaUmaVezSo()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Verificar_ComVinculo_ExigeODocumentoEConsultaUmaVezSo));
        Guid convocacao = await ConvocarAsync(candidata);
        SituacaoDoDocumento(await DocumentosAsync(candidata, convocacao)).Should().Be("PODE_SER_EXIGIDO");
        _academico.PossuiVinculo = true;

        JsonElement primeira = await VerificarAsync(candidata, convocacao);
        _academico.PossuiVinculo = false;
        JsonElement segunda = await VerificarAsync(candidata, convocacao);

        Conferir(primeira, "COM_VINCULO", respondida: true, podeVerificar: false);
        segunda.ToString().Should().Be(primeira.ToString());
        (await NoFormularioAsync(candidata, convocacao)).ToString().Should().Be(primeira.ToString());
        _academico.Consultas.Should().Be(1);
        SituacaoDoDocumento(await DocumentosAsync(candidata, convocacao)).Should().Be("PENDENTE");
    }

    [Fact(DisplayName = "Sem resposta do sistema acadêmico o pedido responde 200 e continua pendente, sem nada gravado")]
    public async Task Verificar_SemResposta_ContinuaPendente()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Verificar_SemResposta_ContinuaPendente));
        Guid convocacao = await ConvocarAsync(candidata);

        Conferir(await VerificarAsync(candidata, convocacao), "PENDENTE", respondida: false, podeVerificar: true);

        (await GuardadasAsync(candidata)).Should().Be(0);
    }

    [Fact(DisplayName = "Fora do prazo e na convocação que não é da candidata, a verificação é recusada sem consultar")]
    public async Task Verificar_ForaDoPrazoOuDeOutraConvocacao_Recusa()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Verificar_ForaDoPrazoOuDeOutraConvocacao_Recusa));
        Guid convocacao = await ConvocarAsync(candidata);

        await ConferirRecusasAsync(candidata.VerificarVinculoAsync(Guid.CreateVersion7()),
            HttpStatusCode.NotFound, (null, "uniplus.selecao.preenchimento_da_convocacao.convocacao_nao_encontrada"));
        candidata.IrPara(FimDoEnvio.AddDays(1));
        await ConferirRecusasAsync(candidata.VerificarVinculoAsync(convocacao),
            HttpStatusCode.UnprocessableEntity, (null, "uniplus.selecao.formulario_processo.envio_fora_do_prazo"));

        Conferir(await NoFormularioAsync(candidata, convocacao), "PENDENTE", respondida: false, podeVerificar: false);
        _academico.Consultas.Should().Be(0);
    }

    [Fact(DisplayName = "Enquanto espera o sistema acadêmico, a verificação não segura transação no banco")]
    public async Task Verificar_DuranteAEspera_NaoSeguraTransacao()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Verificar_DuranteAEspera_NaoSeguraTransacao));
        Guid convocacao = await ConvocarAsync(candidata);
        await using WebApplicationFactory<HostAssemblyMarker> host = candidata.HostComTransacoesDoPedido($"/convocacoes/{convocacao}/consulta-de-vinculo");
        using HttpClient cliente = host.CreateClient();
        TransacoesDoPedido transacoes = host.Services.GetRequiredService<TransacoesDoPedido>();
        int? abertas = null;
        _academico.PossuiVinculo = true;
        _academico.DuranteAEspera = async () => abertas = await transacoes.AbertasAsync();

        using HttpResponseMessage resposta = await candidata.VerificarVinculoAsync(convocacao, cliente);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        transacoes.Aberturas.Should().BeGreaterThan(0);
        abertas.Should().Be(0);
    }

    [Fact(DisplayName = "Dois pedidos ao mesmo tempo com respostas diferentes: fica uma só, e os dois devolvem a mesma")]
    public async Task Guardar_AoMesmoTempo_FicaUmaSo()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Guardar_AoMesmoTempo_FicaUmaSo));
        ChamadaDaVerificacao chamada = new(FaseDaChamada, 1);

        VinculoVerificado[] devolvidas = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(i => GuardarAsync(candidata, chamada, possui: i % 2 == 0, FimDoEnvio.AddMinutes(i))));

        devolvidas.Distinct().Should().ContainSingle();
        (await GuardadasAsync(candidata)).Should().Be(1);
    }

    [Fact(DisplayName = "A resposta vale só para a chamada em que se verificou")]
    public async Task Guardar_OutraChamada_NaoReaproveita()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Guardar_OutraChamada_NaoReaproveita));
        await GuardarAsync(candidata, new(FaseDaChamada, 1), possui: true, FimDoEnvio);

        (await candidata.ConsultarAsync(db => new ConsultasDeVinculoRepository(db)
            .ObterAsync(new(FaseDaChamada, 2), [candidata.InscricaoId], CancellationToken.None))).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem conduz a chamada vê a resposta guardada para ela; na segunda chamada, ainda não verificado")]
    public async Task Ler_DosConvocados_CadaChamadaComASuaResposta()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Ler_DosConvocados_CadaChamadaComASuaResposta));
        await ConvocarAsync(candidata);
        await candidata.ConvocarNaSegundaChamadaAsync("AC");
        await GuardarAsync(candidata, new(FaseDaChamada, 1), possui: true, FimDoEnvio);

        (await SituacaoNaChamadaAsync(candidata, 1)).Should().Be(SituacaoDoVinculoAtivo.ComVinculo);
        (await SituacaoNaChamadaAsync(candidata, 2)).Should().Be(SituacaoDoVinculoAtivo.Pendente);
    }

    private async Task<SituacaoDoVinculoAtivo> SituacaoNaChamadaAsync(CandidataInscritaDeTeste candidata, int numero)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        ChamadaPublicadaView chamada = (await escopo.ServiceProvider.GetRequiredService<IChamadasPublicadasReader>()
            .DoProcessoAsync(candidata.Processo.Id, CancellationToken.None)).Single(publicada => publicada.Numero == numero);
        return (await escopo.ServiceProvider.GetRequiredService<IVinculoDosConvocados>()
            .LerAsync(candidata.Processo.Id, chamada.ChamadaId, [candidata.InscricaoId])).Value![candidata.InscricaoId];
    }

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nome) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, MontarComDocumentoDeQuemTemVinculo(nome), vinculo: _academico);

    private static async Task<Guid> ConvocarAsync(CandidataInscritaDeTeste candidata) =>
        (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];

    private static async Task<JsonElement> VerificarAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        using HttpResponseMessage resposta = await candidata.VerificarVinculoAsync(convocacao);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        return corpo;
    }

    private static async Task<JsonElement> NoFormularioAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await AbrirAsync(candidata, convocacao)).GetProperty("consultaDeVinculo");

    private static void Conferir(JsonElement consulta, string situacao, bool respondida, bool podeVerificar)
    {
        consulta.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be(situacao);
        (consulta.GetProperty("consultadaEm").ValueKind != JsonValueKind.Null).Should().Be(respondida);
        consulta.GetProperty("podeVerificar").GetBoolean().Should().Be(podeVerificar);
    }

    private static async Task ConferirNoComprovanteAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, int numero, (string Codigo, string Rotulo, bool Respondida) esperado)
    {
        using HttpResponseMessage lido = await candidata.ComprovanteAsync(convocacao, Habilitacao, numero);
        JsonElement corpo = await lido.Content.ReadFromJsonAsync<JsonElement>();
        lido.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        JsonElement consulta = corpo.GetProperty("consultaDeVinculo");
        JsonElement situacao = consulta.GetProperty("situacao");
        (situacao.GetProperty("codigo").GetString()!, situacao.GetProperty("rotulo").GetString()!,
            consulta.GetProperty("consultadaEm").ValueKind != JsonValueKind.Null).Should().Be(esperado);
        consulta.TryGetProperty("podeVerificar", out _).Should().BeFalse();
    }

    private static string? SituacaoDoDocumento(JsonElement documentos) =>
        Documento(documentos, DocumentoDeQuemTemVinculo).GetProperty("situacao").GetProperty("codigo").GetString();

    private static Task<int> GuardadasAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(db =>
        db.Set<ConsultaDeVinculoRecord>().CountAsync(c => c.InscricaoId == candidata.InscricaoId));

    private static Task<VinculoVerificado> GuardarAsync(
        CandidataInscritaDeTeste candidata, ChamadaDaVerificacao chamada, bool possui, DateTimeOffset em) =>
        candidata.ConsultarAsync(async db => (await new ConsultasDeVinculoRepository(db).GuardarAsync(
            chamada, new Dictionary<Guid, bool> { [candidata.InscricaoId] = possui }, em, CancellationToken.None))[candidata.InscricaoId]);
}

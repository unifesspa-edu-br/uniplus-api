namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static EncerramentoDaConvocacaoDeTeste;
using static ProcessoComHabilitacaoDeTeste;

using DoisFormularios = ProcessoComDoisFormulariosNaHabilitacaoDeTeste;

/// <summary>
/// O fim do prazo de quem tem mais de uma convocação e o encerramento que disputa com o adiamento da chamada ou com um novo envio.
/// Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DisputaNoEncerramentoDaConvocacaoTests(CascadingFixture fixture, HostDoFimDoPrazoNasConvocacoes ambiente)
    : IClassFixture<HostDoFimDoPrazoNasConvocacoes>
{
    private const char ConteudoNovo = 'b';
    private static readonly DateTimeOffset DepoisDoFim = FimDoEnvio.AddMinutes(1);
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);

    [Fact(DisplayName = "Duas convocações da mesma pessoa com prazos diferentes se encerram cada uma no seu fim")]
    public async Task Encerrar_DuasConvocacoes_CadaUmaNoSeuFim()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(
            MontarComPreHabilitacao(nameof(Encerrar_DuasConvocacoes_CadaUmaNoSeuFim)));
        (Guid anterior, Guid habilitacao, Guid[] arquivos) = await EnviarNasDuasAsync(candidata);
        DateTimeOffset novoFim = FimDoEnvio.AddDays(3);
        await AdiarAsync(candidata, habilitacao, novoFim);

        candidata.IrPara(DepoisDoFim);
        (await EncerrarAsync(candidata)).Should().Be(1);
        (await EncerradoEmAsync(candidata, anterior)).Should().Be(FimDoEnvio);
        (await EncerradoEmAsync(candidata, habilitacao)).Should().BeNull();
        (await MarcadosAsync(candidata)).Should().BeEmpty("os arquivos são da convocação que ainda está no prazo");

        candidata.IrPara(novoFim.AddMinutes(1));
        (await EncerrarAsync(candidata)).Should().Be(1);
        (await EncerradoEmAsync(candidata, anterior)).Should().Be(FimDoEnvio);
        (await MarcadosAsync(candidata)).Should().BeEquivalentTo(new Dictionary<Guid, DateTimeOffset> { [arquivos[0]] = novoFim, [arquivos[1]] = novoFim });
    }

    [Fact(DisplayName = "Dois formulários da mesma pessoa que vencem juntos se encerram os dois, cada um com o próprio comprovante")]
    public async Task Encerrar_DoisFormulariosNoMesmoFim_EncerraOsDois()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(
            MontarComPreHabilitacao(nameof(Encerrar_DoisFormulariosNoMesmoFim_EncerraOsDois)));
        (Guid anterior, Guid habilitacao, Guid[] arquivos) = await EnviarNasDuasAsync(candidata);
        candidata.IrPara(DepoisDoFim);

        (await EncerrarAsync(candidata)).Should().Be(2);

        (await EncerradoEmAsync(candidata, anterior)).Should().Be(FimDoEnvio);
        (await EncerradoEmAsync(candidata, habilitacao)).Should().Be(FimDoEnvio);
        (await MarcadosAsync(candidata)).Keys.Should().BeEquivalentTo(arquivos);
    }

    [Fact(DisplayName = "Dois formulários da mesma convocação se encerram cada um com o próprio comprovante")]
    public async Task Encerrar_DoisFormulariosDaMesmaConvocacao_CadaUmComOProprioComprovante()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(
            DoisFormularios.MontarComDocumentos(nameof(Encerrar_DoisFormulariosDaMesmaConvocacao_CadaUmComOProprioComprovante)),
            new Dictionary<string, JsonElement> { [DoisFormularios.PerguntaDaInscricao] = JsonSerializer.SerializeToElement(false) });
        (Guid convocacao, Guid arquivo) = await ConvocarEEnviarAsync(candidata);
        candidata.IrPara(FimDoEnvio.AddDays(-1));
        await EnviarFormularioAsync(candidata, convocacao, DoisFormularios.Complemento, new { });
        candidata.IrPara(DepoisDoFim);

        (await EncerrarAsync(candidata)).Should().Be(2);

        (await MarcadosAsync(candidata)).Should().Equal(new Dictionary<Guid, DateTimeOffset> { [arquivo] = FimDoEnvio });
        (await PendentesAsync(candidata)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento anexado por uma convocação e enviado por outra recebe o fim da que enviou")]
    public async Task Encerrar_AnexadoPorOutraConvocacao_ValeOFimDeQuemEnviou()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(Montar(nameof(Encerrar_AnexadoPorOutraConvocacao_ValeOFimDeQuemEnviou)));
        Guid primeira = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        Guid segunda = await candidata.ConvocarNaSegundaChamadaAsync("AC");
        await AdiarAsync(candidata, segunda, FimDoEnvio.AddDays(3));
        Guid arquivo = (await AnexarVerificadoAsync(candidata, segunda, DocumentoDeTodos)).Arquivo;
        await EnviarAsync(candidata, primeira);

        candidata.IrPara(DepoisDoFim);
        (await EncerrarAsync(candidata)).Should().Be(1);

        (await MarcadosAsync(candidata)).Should().Equal(new Dictionary<Guid, DateTimeOffset> { [arquivo] = FimDoEnvio });
    }

    [Fact(DisplayName = "Enquanto o encerramento grava, o adiamento da chamada espera; gravado, ele segue")]
    public async Task Encerrar_AdiamentoAoMesmoTempo_EsperaAGravacao()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(Montar(nameof(Encerrar_AdiamentoAoMesmoTempo_EsperaAGravacao)));
        await ConvocarEEnviarAsync(candidata);
        candidata.IrPara(DepoisDoFim);
        Func<Task> adiar = () => TravarComoOAdiamentoAsync(candidata);

        int encerrados = await ComARevisaoRetidaAsync(candidata, host => EncerrarAsync(candidata, host.Services), async () =>
            (await adiar.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.LockNotAvailable));

        encerrados.Should().Be(1);
        await TravarComoOAdiamentoAsync(candidata);
        (await MarcadosAsync(candidata)).Should().ContainSingle();
    }

    [Fact(DisplayName = "O novo envio que perde a disputa para o encerramento é recusado, e o arquivo já enviado fica guardado")]
    public async Task Encerrar_NovoEnvioAoMesmoTempo_SoUmConclui()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(Montar(nameof(Encerrar_NovoEnvioAoMesmoTempo_SoUmConclui)));
        (Guid convocacao, Guid arquivo) = await ConvocarEEnviarAsync(candidata);
        string etag = await ETagAsync(candidata, convocacao);

        HttpStatusCode recusa = await ComARevisaoRetidaAsync(candidata, host => EnviarPorAsync(host, candidata, convocacao, etag), async () =>
        {
            candidata.IrPara(DepoisDoFim);
            (await EncerrarAsync(candidata).WaitAsync(Limite)).Should().Be(1);
        });

        recusa.Should().Be(HttpStatusCode.Conflict);
        (await ComprovantesAsync(candidata, convocacao)).Should().ContainSingle();
        (await MarcadosAsync(candidata)).Should().Equal(new Dictionary<Guid, DateTimeOffset> { [arquivo] = FimDoEnvio });
    }

    [Fact(DisplayName = "O novo envio gravado antes do encerramento mantém seu comprovante e seus arquivos")]
    public async Task Encerrar_NovoEnvioGravouAntes_ValeONovoComprovante()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(Montar(nameof(Encerrar_NovoEnvioGravouAntes_ValeONovoComprovante)));
        (Guid convocacao, Guid antigo) = await ConvocarEEnviarAsync(candidata);
        Guid novo = await TrocarArquivoAsync(candidata, convocacao, antigo);
        candidata.IrPara(FimDoEnvio.AddDays(-1));
        int numero = await EncerrarDuranteReenvioAsync(candidata, convocacao);
        (await EncerradoEmAsync(candidata, convocacao)).Should().BeNull();
        (await MarcadosAsync(candidata)).Should().BeEmpty();
        Guid comprovante = await ConferirUltimoComprovanteAsync(candidata, convocacao, numero);
        (await EncerrarAsync(candidata)).Should().Be(1);
        (await EncerradoEmAsync(candidata, convocacao)).Should().Be(FimDoEnvio);
        (await MarcadosAsync(candidata)).Should().Equal(new Dictionary<Guid, DateTimeOffset> { [novo] = FimDoEnvio });
        (await ConferirUltimoComprovanteAsync(candidata, convocacao, numero)).Should().Be(comprovante);
    }

    private static async Task<Guid> TrocarArquivoAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid antigo)
    {
        Guid novo = (await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos, conteudo: ConteudoNovo)).Arquivo;
        using HttpResponseMessage retirado = await candidata.RemoverArquivoAsync(convocacao, Habilitacao, antigo);
        retirado.IsSuccessStatusCode.Should().BeTrue(await retirado.Content.ReadAsStringAsync());
        return novo;
    }

    private async Task<int> EncerrarDuranteReenvioAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        string etag = await ETagAsync(candidata, convocacao);
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DoReenvio(convocacao);
        await using WebApplicationFactory<HostAssemblyMarker> encerramento = PreAnalisePelaRotaDeTeste.JaNoAr(EsperaPelaTravaNoHost.Derivar(candidata.Host));
        await using WebApplicationFactory<HostAssemblyMarker> envio = PreAnalisePelaRotaDeTeste.JaNoAr(candidata.HostComPausa(retencao));
        using HttpClient cliente = envio.CreateClient();
        return await AguardarEnvioEEncerramentoAsync(candidata, convocacao, etag, cliente, retencao, encerramento.Services);
    }

    private async Task<int> AguardarEnvioEEncerramentoAsync(CandidataInscritaDeTeste candidata, Guid convocacao, string etag,
        HttpClient cliente, RetencaoDaConfirmacaoDeTeste retencao, IServiceProvider servicos)
    {
        TaskCompletionSource<int> numero = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int>? esperando = null;
        await retencao.EnquantoRetidoAsync(EnviarComReciboAsync(candidata, convocacao, etag, cliente, numero), async () =>
        {
            candidata.IrPara(DepoisDoFim);
            esperando = EncerrarAsync(candidata, servicos);
            await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, "UPDATE selecao.inscricoes");
            esperando.IsCompleted.Should().BeFalse();
        }, HttpStatusCode.OK);
        (await esperando!.WaitAsync(Limite)).Should().Be(1);
        return await numero.Task.WaitAsync(Limite);
    }

    private static async Task<HttpResponseMessage> EnviarComReciboAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, string etag, HttpClient cliente, TaskCompletionSource<int> numero)
    {
        HttpResponseMessage resposta = await candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, etag, cliente: cliente);
        if (resposta.IsSuccessStatusCode)
        {
            JsonElement recibo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
            numero.SetResult(recibo.GetProperty("numeroDoComprovante").GetInt32());
        }
        return resposta;
    }

    private static async Task<Guid> ConferirUltimoComprovanteAsync(CandidataInscritaDeTeste candidata, Guid convocacao, int numero)
    {
        List<Domain.Entities.ComprovanteInscricao> comprovantes = await ComprovantesAsync(candidata, convocacao);
        comprovantes.Should().HaveCount(2);
        numero.Should().Be(comprovantes.Count);
        comprovantes[1].Instante.Should().Be(FimDoEnvio.AddDays(-1));
        // O arquivo novo só consta no segundo comprovante: pelo primeiro, o encerramento não o marcaria.
        comprovantes.Select(ConteudosDe).Should().BeEquivalentTo(
            [new[] { new string('a', 64) }, [new string(ConteudoNovo, 64)]], static opcoes => opcoes.WithStrictOrdering());
        return comprovantes[1].Id;
    }

    private static string[] ConteudosDe(Domain.Entities.ComprovanteInscricao comprovante) =>
        [.. comprovante.Documentos.SelectMany(static documento => documento.Arquivos).Select(static arquivo => arquivo.HashSha256)];

    /// <summary>Inicia a operação, faz o que se pede enquanto ela espera para mudar a revisão da inscrição e devolve o resultado dela.</summary>
    private static async Task<T> ComARevisaoRetidaAsync<T>(
        CandidataInscritaDeTeste candidata, Func<WebApplicationFactory<HostAssemblyMarker>, Task<T>> operacao, Func<Task> enquantoEspera)
    {
        PausaNoAvancoDaRevisao pausa = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = candidata.HostComPausa(pausa);
        Task<T> retida = operacao(host);
        try
        {
            await pausa.Aguardando.WaitAsync(Limite);
            await enquantoEspera();
        }
        finally { pausa.Liberar(); }

        return await retida.WaitAsync(Limite);
    }

    private static async Task<HttpStatusCode> EnviarPorAsync(
        WebApplicationFactory<HostAssemblyMarker> host, CandidataInscritaDeTeste candidata, Guid convocacao, string etag)
    {
        using HttpClient cliente = host.CreateClient();
        using HttpResponseMessage resposta = await candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, etag, cliente: cliente);
        return resposta.StatusCode;
    }

    // Por último, a pessoa envia de novo a pré-habilitação: o comprovante mais recente dela não é o da habilitação.
    private static async Task<(Guid Anterior, Guid Habilitacao, Guid[] Arquivos)> EnviarNasDuasAsync(CandidataInscritaDeTeste candidata)
    {
        Guid anterior = await candidata.ConvocarNaPreHabilitacaoAsync("AC");
        await EnviarPreHabilitacaoAsync(candidata, anterior);
        Guid habilitacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        Guid rg = (await AnexarVerificadoAsync(candidata, habilitacao, DocumentoDeTodos)).Arquivo;
        Guid rural = (await AnexarVerificadoAsync(candidata, habilitacao, DocumentoDoTrabalhadorRural)).Arquivo;
        await EnviarAsync(candidata, habilitacao);
        candidata.IrPara(FimDoEnvio.AddDays(-1));
        await EnviarPreHabilitacaoAsync(candidata, anterior);
        return (anterior, habilitacao, [rg, rural]);
    }

    private static Task EnviarPreHabilitacaoAsync(CandidataInscritaDeTeste candidata, Guid convocacao) => EnviarFormularioAsync(
        candidata, convocacao, PreHabilitacao, new { respostas = new Dictionary<string, bool> { [DadoDoTrabalhadorRural] = true } });

    private static async Task EnviarFormularioAsync(CandidataInscritaDeTeste candidata, Guid convocacao, string formulario, object respostas)
    {
        using HttpResponseMessage aberto = await candidata.AbrirAsync(convocacao, formulario);
        JsonElement guardado = await aberto.Content.ReadFromJsonAsync<JsonElement>();
        using HttpResponseMessage enviado = await candidata.EnviarFormularioAsync(
            convocacao, formulario, respostas, guardado.GetProperty("eTag").GetString());
        enviado.StatusCode.Should().Be(HttpStatusCode.OK, await enviado.Content.ReadAsStringAsync());
    }

    // O adiamento prende a linha do processo com esta mesma instrução; aqui, sem esperar por ela.
    private static Task<int> TravarComoOAdiamentoAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(db =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM selecao.processos_seletivos WHERE id = {candidata.Processo.Id} FOR NO KEY UPDATE NOWAIT"));

    private Task<CandidataInscritaDeTeste> InscreverAsync(
        Domain.Entities.ProcessoSeletivo processo, IReadOnlyDictionary<string, JsonElement>? respostas = null) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, processo, respostas, host: ambiente.Host);
}

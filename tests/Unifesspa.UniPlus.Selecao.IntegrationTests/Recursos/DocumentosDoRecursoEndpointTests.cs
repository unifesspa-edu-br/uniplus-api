namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Verificador.Contratos;

using static Unifesspa.UniPlus.Testes.Compartilhado.RecursoContraAClassificacaoDoPsr;

/// <summary>A pessoa candidata envia, abre e retira os documentos do recurso pela API, com o banco real.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class DocumentosDoRecursoEndpointTests(CascadingFixture fixture)
{
    private const string Acesso = "acesso-arquivo-do-candidato";

    [Fact(DisplayName = "A pessoa envia o arquivo antes de recorrer, recorre, troca o arquivo e altera; cada versão fica com o seu arquivo")]
    public async Task CaminhoCompleto()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        Guid anterior = await documentos.EnviarEmVersaoAsync();
        (await documentos.RecursosDosDocumentosAsync()).Should().Equal(await RecursoGravadoAsync(documentos));
        await documentos.VerificarAsync(anterior, VeredictoDaVerificacao.Verificado, SituacaoDoArquivoDoCandidato.Verificado);
        await ConferirQueAbreAsync(documentos, anterior);

        await ConferirStatusAsync(documentos.RetirarAsync(anterior), HttpStatusCode.NoContent);
        Guid novo = await documentos.EnviarAsync();
        await Ler(documentos.Cenario.AlterarAsync(Pedido(), "\"1\""), HttpStatusCode.OK);

        (await ArquivosAsync(documentos.Cenario.ObterComprovanteAsync(1))).Should().Equal(anterior);
        (await ArquivosAsync(documentos.Cenario.ObterComprovanteAsync(2))).Should().Equal(novo);
        (await ArquivosAsync(documentos.Cenario.ObterAsync())).Should().Equal(novo);
        await ConferirQueAbreAsync(documentos, anterior);
    }

    [Fact(DisplayName = "O formulário mostra o arquivo enviado antes da apresentação; retirado, ele não entra no recurso")]
    public async Task EnviadoAntesDeRecorrer_ApareceNoFormularioESaiAoRetirar()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        Guid arquivo = await documentos.EnviarAsync();
        (await ArquivosAsync(documentos.Cenario.ObterFormularioAsync())).Should().Equal(arquivo);

        await ConferirStatusAsync(documentos.RetirarAsync(arquivo), HttpStatusCode.NoContent);
        await Ler(documentos.Cenario.ApresentarAsync(Pedido()), HttpStatusCode.Created);

        (await ArquivosAsync(documentos.Cenario.ObterFormularioAsync())).Should().BeEmpty();
        (await ArquivosAsync(documentos.Cenario.ObterAsync())).Should().BeEmpty();
    }

    [Fact(DisplayName = "O arquivo retirado antes de constar de versão é apagado e não abre mais")]
    public async Task Retirar_ForaDeVersao_Apaga()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        Guid arquivo = await documentos.EnviarAsync();
        await documentos.VerificarAsync(arquivo, VeredictoDaVerificacao.Verificado, SituacaoDoArquivoDoCandidato.Verificado);

        await ConferirStatusAsync(documentos.RetirarAsync(arquivo), HttpStatusCode.NoContent);

        (await documentos.LerAsync(arquivo)).Should().BeNull();
        await ConferirStatusAsync(documentos.AbrirAsync(arquivo), HttpStatusCode.NotFound);
    }

    [Theory(DisplayName = "O resultado ruim que chega depois do prazo aparece no recurso e no comprovante, com a mesma versão e o recurso valendo")]
    [InlineData(VeredictoDaVerificacao.Recusado, SituacaoDoArquivoDoCandidato.Recusado, "Recusado")]
    [InlineData(VeredictoDaVerificacao.ReenvioNecessario, SituacaoDoArquivoDoCandidato.ReenvioNecessario, "Não recebido")]
    public async Task ResultadoDepoisDoPrazo_MantemAVersao(VeredictoDaVerificacao veredicto, SituacaoDoArquivoDoCandidato esperada, string rotulo)
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        Guid arquivo = await documentos.EnviarEmVersaoAsync();
        string codigo = await CodigoDeVerificacaoAsync(documentos.Cenario.ObterComprovanteAsync(1));
        documentos.Cenario.Relogio.SetUtcNow(Fim);
        await documentos.VerificarAsync(arquivo, veredicto, esperada);

        (await CodigoDeVerificacaoAsync(documentos.Cenario.ObterComprovanteAsync(1))).Should().Be(codigo);
        (await CodigoDeVerificacaoAsync(documentos.Cenario.ApresentarAsync(Pedido()))).Should().Be(codigo);
        await ConferirSituacaoSemPedirNovoEnvioAsync(documentos.Cenario.ObterComprovanteAsync(1), rotulo);
        await ConferirSituacaoSemPedirNovoEnvioAsync(documentos.Cenario.ObterAsync(), rotulo);
        await ConferirStatusAsync(documentos.AbrirAsync(arquivo), HttpStatusCode.UnprocessableEntity);
    }

    [Fact(DisplayName = "Apresentar e alterar o recurso com documento não grava nada nas respostas da inscrição")]
    public async Task RecursoComDocumento_NaoMudaAsRespostasDaInscricao()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        List<Guid> antes = await documentos.RespostasDaInscricaoAsync();

        await documentos.EnviarEmVersaoAsync();
        await Ler(documentos.Cenario.AlterarAsync(Pedido("Peço também a revisão do peso da prova de matemática."), "\"1\""), HttpStatusCode.OK);

        (await documentos.RespostasDaInscricaoAsync()).Should().Equal(antes);
    }

    [Fact(DisplayName = "O primeiro arquivo e a apresentação simultâneos ficam no mesmo recurso, na ordem que for")]
    public async Task PrimeiroArquivoEApresentacaoSimultaneos_MesmoRecurso()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);

        HttpStatusCode[] respostas = await SimultaneosAsync(
            documentos.Cenario, documentos.IniciarAsync, () => documentos.Cenario.ApresentarAsync(Pedido()));

        respostas.Should().OnlyContain(static codigo => codigo == HttpStatusCode.Created);
        (await documentos.RecursosDosDocumentosAsync()).Should().Equal(await RecursoGravadoAsync(documentos));
    }

    [Fact(DisplayName = "Dois primeiros arquivos simultâneos da mesma exigência ficam num documento só")]
    public async Task PrimeirosArquivosSimultaneos_UmDocumento()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);

        HttpStatusCode[] respostas = await SimultaneosAsync(documentos.Cenario, documentos.IniciarAsync, documentos.IniciarAsync);

        respostas.Should().OnlyContain(static codigo => codigo == HttpStatusCode.Created);
        (await documentos.RecursosDosDocumentosAsync()).Should().ContainSingle();
    }

    [Fact(DisplayName = "Outra pessoa autenticada não envia, confirma, abre nem retira arquivo do recurso")]
    public async Task OutraPessoa_NaoEncontra()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        Guid arquivo = await documentos.EnviarAsync();

        await ConferirQueNaoEncontraAsync(
            (metodo, rota, corpo) => documentos.Cenario.PedirComoOutraPessoaAsync(metodo, rota, Acesso, corpo), documentos.Cenario.DocumentosDoRecurso, arquivo);
        await ConferirStatusAsync(documentos.Cenario.PedirComoOutraPessoaAsync(
            HttpMethod.Post, $"{documentos.Cenario.DocumentosDoRecurso}/envios", Acesso, DocumentosDoRecursoPeloEndpoint.PedidoDeEnvio()), HttpStatusCode.NotFound);

        (await documentos.LerAsync(arquivo))!.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
    }

    [Fact(DisplayName = "As rotas da inscrição não encontram o arquivo do recurso, nem para a própria pessoa")]
    public async Task RotasDaInscricao_NaoEncontramOArquivoDoRecurso()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        Guid arquivo = await documentos.EnviarAsync();
        await documentos.VerificarAsync(arquivo, VeredictoDaVerificacao.Verificado, SituacaoDoArquivoDoCandidato.Verificado);

        await ConferirQueNaoEncontraAsync(
            (metodo, rota, corpo) => documentos.Cenario.PedirAsync(metodo, rota, Acesso, corpo), documentos.Cenario.DocumentosDaInscricao, arquivo);

        (await documentos.LerAsync(arquivo)).Should().NotBeNull();
    }

    [Theory(DisplayName = "O resultado da verificação que chega depois de o arquivo constar de versão é gravado, qualquer que seja")]
    [InlineData(VeredictoDaVerificacao.Verificado, SituacaoDoArquivoDoCandidato.Verificado)]
    [InlineData(VeredictoDaVerificacao.Recusado, SituacaoDoArquivoDoCandidato.Recusado)]
    [InlineData(VeredictoDaVerificacao.ReenvioNecessario, SituacaoDoArquivoDoCandidato.ReenvioNecessario)]
    public async Task ResultadoDepoisDaVersao_Gravado(VeredictoDaVerificacao veredicto, SituacaoDoArquivoDoCandidato esperada)
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        Guid arquivo = await documentos.EnviarEmVersaoAsync();

        await documentos.VerificarAsync(arquivo, veredicto, esperada);

        (await documentos.LerAsync(arquivo))!.ApresentadoEm.Should().Be(documentos.Cenario.Relogio.GetUtcNow());
    }

    [Fact(DisplayName = "O arquivo que consta de versão não é retirado durante a verificação; depois dela, sai e continua guardado e acessível")]
    public async Task Retirar_ConstaDeVersao_SoDepoisDaVerificacao()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        Guid arquivo = await documentos.EnviarEmVersaoAsync();

        JsonElement problema = await Ler(documentos.RetirarAsync(arquivo), HttpStatusCode.Conflict);
        await documentos.VerificarAsync(arquivo, VeredictoDaVerificacao.Verificado, SituacaoDoArquivoDoCandidato.Verificado);
        await ConferirStatusAsync(documentos.RetirarAsync(arquivo), HttpStatusCode.NoContent);

        problema.ToString().Should().Contain(RecursoErrorCodes.DocumentoEmVerificacao);
        (await documentos.LerAsync(arquivo))!.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Retirado);
        await ConferirQueAbreAsync(documentos, arquivo);
    }

    [Fact(DisplayName = "O arquivo recusado não abre, nem depois de retirado")]
    public async Task Abrir_Recusado_Nega()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        Guid arquivo = await documentos.EnviarEmVersaoAsync();
        await documentos.VerificarAsync(arquivo, VeredictoDaVerificacao.Recusado, SituacaoDoArquivoDoCandidato.Recusado);

        await ConferirStatusAsync(documentos.AbrirAsync(arquivo), HttpStatusCode.UnprocessableEntity);
        await ConferirStatusAsync(documentos.RetirarAsync(arquivo), HttpStatusCode.NoContent);
        await ConferirStatusAsync(documentos.AbrirAsync(arquivo), HttpStatusCode.UnprocessableEntity);
    }

    [Fact(DisplayName = "O envio que esperou uma retificação além do fim do prazo é recusado: o instante é lido depois da espera")]
    public async Task EsperaPassouDoFim_RecusaForaDoPrazo()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        CenarioDoRecursoPeloEndpoint cenario = documentos.Cenario;
        cenario.Relogio.SetUtcNow(Fim.AddMinutes(-1));
        await using SessaoQueRetemProcessoOuRascunho retificacao = await SessaoQueRetemProcessoOuRascunho.AbrirAsync(cenario.Conexao, cenario.ProcessoId);
        Task<HttpResponseMessage> envio = documentos.IniciarAsync();
        await retificacao.AguardarOperacaoEsperandoAsync();
        cenario.Relogio.SetUtcNow(Fim);
        await retificacao.LiberarAsync();

        (await Ler(envio, HttpStatusCode.UnprocessableEntity)).ToString().Should().Contain(RecursoErrorCodes.ForaDoPrazo);
        (await documentos.RecursosDosDocumentosAsync()).Should().BeEmpty();
    }

    private static async Task<Guid[]> ArquivosAsync(Task<HttpResponseMessage> envio) =>
        [.. (await Ler(envio, HttpStatusCode.OK)).GetProperty("documentos").EnumerateArray().Select(static documento => documento.GetProperty("arquivoId").GetGuid())];

    private static async Task<string> CodigoDeVerificacaoAsync(Task<HttpResponseMessage> envio) =>
        (await Ler(envio, HttpStatusCode.OK)).GetProperty("codigoDeVerificacao").GetString()!;

    private static async Task ConferirSituacaoSemPedirNovoEnvioAsync(Task<HttpResponseMessage> envio, string rotulo)
    {
        JsonElement documento = (await Ler(envio, HttpStatusCode.OK)).GetProperty("documentos").EnumerateArray().Should().ContainSingle().Subject;

        documento.GetProperty("situacao").GetProperty("rotulo").GetString().Should().Be(rotulo);
        documento.GetProperty("mensagem").GetString().Should().EndWith("Seu recurso continua valendo.").And.NotContain("Envie");
    }

    private static async Task ConferirQueNaoEncontraAsync(
        Func<HttpMethod, string, object?, Task<HttpResponseMessage>> pedir, string documentos, Guid arquivo)
    {
        await ConferirStatusAsync(
            pedir(HttpMethod.Post, $"{documentos}/envios/{arquivo}/confirmacao", DocumentosDoRecursoPeloEndpoint.PedidoDeConfirmacao()), HttpStatusCode.NotFound);
        await ConferirStatusAsync(pedir(HttpMethod.Get, $"{documentos}/arquivos/{arquivo}/acesso", null), HttpStatusCode.NotFound);
        await ConferirStatusAsync(pedir(HttpMethod.Delete, $"{documentos}/arquivos/{arquivo}", null), HttpStatusCode.NotFound);
    }

    private static async Task ConferirQueAbreAsync(DocumentosDoRecursoPeloEndpoint documentos, Guid arquivo)
    {
        using HttpResponseMessage resposta = await documentos.AbrirAsync(arquivo);
        JsonElement acesso = await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, HttpStatusCode.OK);

        new Uri(acesso.GetProperty("url").GetString()!).AbsolutePath.Should().EndWith(ArquivoDaApresentacao.ChaveDefinitivaDe(arquivo));
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    /// <summary>Envia os dois pedidos enquanto o processo está travado, para que os dois sigam juntos quando a trava é liberada.</summary>
    private static async Task<HttpStatusCode[]> SimultaneosAsync(CenarioDoRecursoPeloEndpoint cenario, params Func<Task<HttpResponseMessage>>[] pedidos)
    {
        await using SessaoQueRetemProcessoOuRascunho trava = await SessaoQueRetemProcessoOuRascunho.AbrirAsync(cenario.Conexao, cenario.ProcessoId);
        Task<HttpResponseMessage>[] envios = [.. pedidos.Select(static pedir => pedir())];
        await trava.AguardarOperacoesEsperandoAsync(envios.Length);
        await trava.LiberarAsync();
        HttpResponseMessage[] respostas = await Task.WhenAll(envios);
        HttpStatusCode[] codigos = [.. respostas.Select(static resposta => resposta.StatusCode)];
        Array.ForEach(respostas, static resposta => resposta.Dispose());

        return codigos;
    }

    private static Task<Guid> RecursoGravadoAsync(DocumentosDoRecursoPeloEndpoint documentos) => documentos.Cenario.NoBancoAsync(
        banco => banco.Set<RecursoApresentado>().AsNoTracking().Where(r => r.PrazoDeRecursoId == documentos.Cenario.PrazoId).Select(static r => r.Id).SingleAsync());

    private static async Task ConferirStatusAsync(Task<HttpResponseMessage> envio, HttpStatusCode esperado)
    {
        using HttpResponseMessage resposta = await envio;
        resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> Ler(Task<HttpResponseMessage> envio, HttpStatusCode esperado)
    {
        using HttpResponseMessage resposta = await envio;
        return await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, esperado);
    }
}

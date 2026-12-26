namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// O campo do formulário da convocação que deixa de se aplicar porque outra resposta mudou: a resposta dele, o documento que ela pede e o
/// arquivo já entregue, para quem se inscreveu e para a banca. Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CampoQueDeixouDeSeAplicarNaConvocacaoTests(CascadingFixture fixture)
{
    private const string TrabalhoRural = "TRABALHADOR_RURAL";
    private const string RotuloDoTrabalhoRural = "Você é trabalhador rural?";
    private const string Pesca = "PESCADOR_ARTESANAL";
    private const string RotuloDaPesca = "Você é pescador artesanal?";
    private const string ArquivoNaoEncontrado = "uniplus.selecao.documento_da_inscricao.arquivo_nao_encontrado";

    private static Dictionary<string, bool> TrabalhaEPesca { get; } = new() { [TrabalhoRural] = true, [Pesca] = true };

    [Theory(DisplayName = "A resposta guardada de um campo que deixou de se aplicar não entra no envio, no comprovante nem na banca, e não pede documento")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Enviar_RespostaGuardadaDeixaDeSeAplicar_FicaForaDoEnvio(bool vaiNoPedido)
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync($"{nameof(Enviar_RespostaGuardadaDeixaDeSeAplicar_FicaForaDoEnvio)}-{vaiNoPedido}");
        PresidenciaDaBancaDeTeste presidencia = await PresidenciaDaBancaDeTeste.DesignarAsync(fixture, candidata.Processo);
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);
        await GuardarAsync(candidata, convocacao, TrabalhaEPesca);
        await ConferirQueODocumentoEhPedidoAsync(candidata, convocacao);

        await EnviarAsync(candidata, convocacao, SemTrabalhoRural(vaiNoPedido));

        await ConferirSemAPescaAsync(candidata, convocacao, comprovante: 1);
        ConferirSemAPescaNaBanca(await presidencia.AbrirCadastroAsync(convocacao));
    }

    [Fact(DisplayName = "O arquivo entregue de um documento que deixou de se aplicar sai do cadastro da banca e não abre por ele")]
    public async Task EnviarDeNovo_DocumentoEntregueDeixaDeSeAplicar_ABancaNaoOListaNemOAbre()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(EnviarDeNovo_DocumentoEntregueDeixaDeSeAplicar_ABancaNaoOListaNemOAbre));
        PresidenciaDaBancaDeTeste presidencia = await PresidenciaDaBancaDeTeste.DesignarAsync(fixture, candidata.Processo);
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);
        await GuardarAsync(candidata, convocacao, TrabalhaEPesca);
        Guid arquivo = (await AnexarVerificadoAsync(candidata, convocacao, DocumentoDaPerguntaFacultativa)).Arquivo;
        await EnviarAsync(candidata, convocacao, TrabalhaEPesca);
        await ConferirComAPescaAsync(candidata, presidencia, convocacao, arquivo);

        await EnviarAsync(candidata, convocacao, SemTrabalhoRural(comAPesca: true));

        await ConferirSemAPescaAsync(candidata, convocacao, comprovante: 2);
        ConferirSemAPescaNaBanca(await presidencia.AbrirCadastroAsync(convocacao), arquivo);
        await ConferirRecusasAsync(presidencia.AbrirArquivoAsync(convocacao, arquivo), HttpStatusCode.NotFound, (null, ArquivoNaoEncontrado));
    }

    // A tela manda de volta a resposta guardada do campo que ela deixou de mostrar; o pedido também pode vir sem ela.
    private static Dictionary<string, bool> SemTrabalhoRural(bool comAPesca) => comAPesca
        ? new() { [TrabalhoRural] = false, [Pesca] = true }
        : new() { [TrabalhoRural] = false };

    private static async Task GuardarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Dictionary<string, bool> respostas)
    {
        using HttpResponseMessage salvo = await candidata.SalvarAsync(
            convocacao, Habilitacao, new { respostas }, await ETagAsync(candidata, convocacao));
        salvo.StatusCode.Should().Be(HttpStatusCode.OK, await salvo.Content.ReadAsStringAsync());
    }

    private static async Task EnviarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Dictionary<string, bool> respostas)
    {
        using HttpResponseMessage enviado = await candidata.EnviarFormularioAsync(
            convocacao, Habilitacao, new { respostas }, await ETagAsync(candidata, convocacao));
        enviado.StatusCode.Should().Be(HttpStatusCode.OK, await enviado.Content.ReadAsStringAsync());
    }

    private static async Task ConferirQueODocumentoEhPedidoAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        Guid exigencia = await ExigenciaAsync(candidata, convocacao, DocumentoDaPerguntaFacultativa);
        await ConferirRecusasAsync(
            candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { respostas = TrabalhaEPesca }, await ETagAsync(candidata, convocacao)),
            HttpStatusCode.UnprocessableEntity, ($"documentos.{exigencia}", "uniplus.selecao.inscricao.documento_obrigatorio_ausente"));
    }

    private static async Task ConferirSemAPescaAsync(CandidataInscritaDeTeste candidata, Guid convocacao, int comprovante)
    {
        JsonElement formulario = await FormularioDoComprovanteAsync(candidata, convocacao, comprovante);
        Itens(formulario.GetProperty("secoes")).Select(static item => item.GetProperty("rotulo").GetString()).Should().Equal(RotuloDoTrabalhoRural);
        Textos(formulario).Should().NotContain(static texto => texto.Contains(RotuloDaPesca, StringComparison.Ordinal));
        formulario.GetProperty("documentos").EnumerateArray().Select(static documento => documento.GetProperty("nome").GetString())
            .Should().Equal($"Documento {DocumentoDaAtividade}");

        JsonElement aberto = await AbrirAsync(candidata, convocacao);
        aberto.GetProperty("respostas").EnumerateObject().Select(static resposta => resposta.Name).Should().Equal(TrabalhoRural);
        (await PescasGravadasAsync(candidata)).Should().Be(0);
    }

    private static async Task<JsonElement> FormularioDoComprovanteAsync(CandidataInscritaDeTeste candidata, Guid convocacao, int numero)
    {
        using HttpResponseMessage lido = await candidata.ComprovanteAsync(convocacao, Habilitacao, numero);
        JsonElement corpo = await lido.Content.ReadFromJsonAsync<JsonElement>();
        lido.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return corpo.GetProperty("formulario");
    }

    private static Task<int> PescasGravadasAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(db =>
        db.RespostasDaInscricao.CountAsync(resposta => resposta.InscricaoId == candidata.InscricaoId && resposta.DadoCodigo == Pesca));

    // Antes de o campo deixar de se aplicar, o comprovante traz a pergunta, e a banca vê a resposta e abre o arquivo.
    private static async Task ConferirComAPescaAsync(
        CandidataInscritaDeTeste candidata, PresidenciaDaBancaDeTeste presidencia, Guid convocacao, Guid arquivo)
    {
        Textos(await FormularioDoComprovanteAsync(candidata, convocacao, numero: 1)).Should().Contain(RotuloDaPesca);
        JsonElement cadastro = await presidencia.AbrirCadastroAsync(convocacao);
        ConferirNaBanca(cadastro, [TrabalhoRural, Pesca], [DocumentoDaPerguntaFacultativa, DocumentoDaAtividade]);
        cadastro.GetRawText().Should().Contain(arquivo.ToString());
        using HttpResponseMessage aberto = await presidencia.AbrirArquivoAsync(convocacao, arquivo);
        aberto.StatusCode.Should().Be(HttpStatusCode.OK, await aberto.Content.ReadAsStringAsync());
    }

    // Nem a pergunta da pesca nem o arquivo entregue podem aparecer em alguma parte do cadastro, e não só onde se espera achá-los.
    private static void ConferirSemAPescaNaBanca(JsonElement cadastro, Guid? arquivo = null)
    {
        ConferirNaBanca(cadastro, [TrabalhoRural], [DocumentoDaAtividade]);
        cadastro.GetRawText().Should().NotContain(Pesca);
        if (arquivo is { } entregue) cadastro.GetRawText().Should().NotContain(entregue.ToString());
    }

    private static void ConferirNaBanca(JsonElement cadastro, string[] dados, string[] documentos)
    {
        Itens(cadastro.GetProperty("dadosDeclarados")).Select(static item => item.GetProperty("dadoCodigo").GetString())
            .Should().BeEquivalentTo(dados);
        cadastro.GetProperty("itens").EnumerateArray().Select(static item => item.GetProperty("exigencia").GetProperty("nome").GetString())
            .Should().Equal(documentos.Select(static documento => $"Documento {documento}"));
    }

    private static IEnumerable<JsonElement> Itens(JsonElement secoes) =>
        secoes.EnumerateArray().SelectMany(static secao => secao.GetProperty("itens").EnumerateArray());

    // Todo texto do comprovante, também o dos grupos e o dos dados calculados.
    private static IEnumerable<string> Textos(JsonElement parte) => parte.ValueKind switch
    {
        JsonValueKind.Object => parte.EnumerateObject().SelectMany(static campo => Textos(campo.Value)),
        JsonValueKind.Array => parte.EnumerateArray().SelectMany(Textos),
        JsonValueKind.String => [parte.GetString()!],
        _ => [],
    };

    private static async Task<Guid> ConvocarNaAmplaAsync(CandidataInscritaDeTeste candidata) =>
        (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) => CandidataInscritaDeTeste.CriarAsync(fixture, Montar(nomeDoProcesso));

    // A condição do documento facultativo cita as duas perguntas e se cumpre nos dois casos: a banca analisa as duas e só pode deixar de
    // mostrar a da pesca porque ela deixou de se aplicar.
    private static ProcessoSeletivo Montar(string nome)
    {
        ProcessoSeletivo processo = ProcessoComBancasNaHabilitacaoDeTeste.Montar(nome, quantasBancas: 1);
        DefinirPerguntas(processo);
        Guid fase = processo.CronogramaFases.Single(static f => f.OrganizadaEmChamadas).Id;
        Guid banca = ProcessoComBancasNaHabilitacaoDeTeste.Bancas(processo)[0];
        Guid etapa = processo.Etapas.Single(e => e.Bancas.Any(b => b.Id == banca)).Id;
        DocumentoExigido daPesca = Exigencia(fase, DocumentoDaPerguntaFacultativa, [Condicao(Pesca, Operador.Igual, true)], etapaId: etapa);
        DocumentoExigido daAtividade = Exigencia(fase, DocumentoDaAtividade,
            [Condicao(TrabalhoRural, Operador.Igual, false), Condicao(Pesca, Operador.Igual, true, clausula: 1)], obrigatorio: false, etapaId: etapa);
        ConferirDefinicao(processo.DefinirDocumentosExigidos(
            [RegraDeComprovacao.CriarRegraDeDocumento(daPesca, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(daAtividade, 1).Value!]));
        return processo;
    }

    // O grupo da família já ocupa a primeira posição do formulário.
    private static void DefinirPerguntas(ProcessoSeletivo processo)
    {
        DadoColetado trabalhoRural = DadoColetadoDeTeste.Coletando(TrabalhoRural, 1).ComRotulo(RotuloDoTrabalhoRural)
            .ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).Construir();
        DadoColetado pesca = DadoColetadoDeTeste.Coletando(Pesca, 2).ComRotulo(RotuloDaPesca)
            .ComObrigatoriedade(Obrigatoriedade.Sempre).ExibidoQuando(ExibicaoDeTeste.Quando(TrabalhoRural, Operador.Igual, true))
            .NaSecao(FormularioDeTeste.Secao).Construir();
        ConferirDefinicao(processo.DefinirDadosColetados(
            FormulariosDoProcessoDeTeste.Codigo(Habilitacao), [trabalhoRural, pesca], CatalogoComAModalidadeDaConvocacao));
    }

    private static void ConferirDefinicao(Result definida) => definida.IsSuccess.Should().BeTrue(
        string.Join(" | ", definida.Errors.Select(static e => $"{e.Field}: {e.Error.Message}").Append(definida.Error?.Message)));
}

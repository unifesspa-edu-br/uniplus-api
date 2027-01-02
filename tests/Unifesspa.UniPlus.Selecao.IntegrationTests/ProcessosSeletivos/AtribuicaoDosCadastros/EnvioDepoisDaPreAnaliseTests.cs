namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComHabilitacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.PreAnalisePelaRotaDeTeste;

/// <summary>
/// A pessoa envia o formulário de novo, com outra resposta, depois que a pré-análise conferiu o primeiro envio. As duas bancas leem o envio
/// atual, e o que a pré-análise conferiu continua registrado. Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EnvioDepoisDaPreAnaliseTests(CascadingFixture fixture)
{
    private const string Pesca = "PESCADOR_ARTESANAL";
    private const string ForaDoPrazo = "uniplus.selecao.formulario_processo.envio_fora_do_prazo";
    private const string EmAnalise = "uniplus.selecao.preenchimento_da_convocacao.cadastro_em_analise";

    [Fact(DisplayName = "O documento que o novo envio deixa de pedir sai do cadastro das duas bancas, e o registro da primeira conferência fica igual")]
    public async Task EnviarDeNovo_RespostaDispensaDocumentoConferido_AsBancasLeemOEnvioAtual()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await AssumidaComDoisDocumentosAsync();
        await ConferirNaBancaAsync(caso, pesca: true);
        DateTimeOffset concluidaEm = await ConcluirAsync(caso);
        IReadOnlyList<DocumentoConferido> conferidos = await PrimeiraConferenciaAsync(caso);
        conferidos.Should().HaveCount(2);

        caso.Candidata.IrPara(concluidaEm.AddMinutes(1));
        await EnviarAsync(caso, pesca: false);
        await ReabrirEConcluirAsync(caso);

        await ConferirNaBancaDeAnaliseAsync(caso);
        (await PrimeiraConferenciaAsync(caso)).Should().BeEquivalentTo(conferidos);
    }

    [Fact(DisplayName = "Com «Não», antes da conclusão não há pedido visível e o envio é recusado; concluída, o pedido aparece e o envio é aceito")]
    public async Task AntesEDepoisDaConclusao_OPedidoApareceEOCadastroConcluidoEnvia()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(AntesEDepoisDaConclusao_OPedidoApareceEOCadastroConcluidoEnvia), permiteEnviarEmAnalise: false);
        object pedido = await PrepararAsync(caso);

        await ConferirResumoAsync(caso, aceita: false, pedidos: 0, aReenviar: 0);
        DateTimeOffset concluidaEm = await ConcluirAsync(caso, pedido);
        caso.Candidata.IrPara(concluidaEm.AddMinutes(1));
        await ConferirResumoAsync(caso, aceita: true, pedidos: 1, aReenviar: 1);
        await AnexarVerificadoAsync(caso.Candidata, caso.ConvocacaoId, DocumentoDeTodos, conteudo: 'b');
        await PreAnalisePelaRotaDeTeste.EnviarAsync(caso);
    }

    [Fact(DisplayName = "Com «Não», concluída a pré-análise, o envio que muda um item não pedido é aceito e passa a valer")]
    public async Task EnviarDeNovo_ItemNaoPedidoComAPreAnaliseConcluida_PassaAValer()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConcluidaComPedidoAsync(
            nameof(EnviarDeNovo_ItemNaoPedidoComAPreAnaliseConcluida_PassaAValer));

        await EnviarAsync(caso, pesca: false);

        await ConferirNaBancaDeAnaliseAsync(caso);
    }

    [Fact(DisplayName = "Com «Não», quando um avaliador da análise assume o cadastro, o envio passa a ser recusado por estar em análise")]
    public async Task EnviarDeNovo_ComOCadastroAssumidoNaAnalise_RecusaPelaAnalise()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConcluidaComPedidoAsync(
            nameof(EnviarDeNovo_ComOCadastroAssumidoNaAnalise_RecusaPelaAnalise));
        await using AssuncaoPelaRotaDeTeste analista = await HabilitarAnalistaAsync(fixture, caso, TipoDeBanca.AnaliseDocumental);
        ConvocadaNaPreAnaliseDeTeste naAnalise = await NaBancaDeAnaliseAsync(caso, analista);
        string etag = await ETagAsync(caso.Candidata, caso.ConvocacaoId);
        // A banca da análise só assume depois do fim do envio: a recusa pelo prazo já existe antes de ela assumir.
        caso.Candidata.IrPara(FimDoEnvio.AddDays(1));
        await ConferirEnvioRecusadoAsync(caso, etag, (null, ForaDoPrazo));

        await ConferirCriadoAsync(naAnalise.AssumirAsync());

        await ConferirEnvioRecusadoAsync(caso, etag, (null, ForaDoPrazo), (null, EmAnalise));
    }

    private static Task ConferirEnvioRecusadoAsync(ConvocadaNaPreAnaliseDeTeste caso, string etag, params (string?, string)[] recusas) =>
        ConferirRecusasAsync(caso.Candidata.EnviarFormularioAsync(caso.ConvocacaoId, Habilitacao, Respostas(pesca: false), etag),
            HttpStatusCode.UnprocessableEntity, recusas);

    private static async Task ConferirResumoAsync(ConvocadaNaPreAnaliseDeTeste caso, bool aceita, int pedidos, int aReenviar)
    {
        using HttpResponseMessage lista = await caso.Candidata.ListarAsync();
        JsonElement corpo = await lista.Content.ReadFromJsonAsync<JsonElement>();
        lista.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        JsonElement daLista = corpo.EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == caso.ConvocacaoId)
            .GetProperty("formularios").EnumerateArray().Single();
        JsonElement daAbertura = (await AbrirAsync(caso.Candidata, caso.ConvocacaoId)).GetProperty("resumo");

        ConferirResumo(daLista, aceita, pedidos, aReenviar);
        ConferirResumo(daAbertura, aceita, pedidos, aReenviar);
    }

    private static void ConferirResumo(JsonElement resumo, bool aceita, int pedidos, int aReenviar)
    {
        resumo.GetProperty("aceitaEnvio").GetBoolean().Should().Be(aceita);
        resumo.GetProperty("itensComPedidoDeReenvio").GetInt32().Should().Be(pedidos);
        resumo.GetProperty("itensAReenviar").GetInt32().Should().Be(aReenviar);
    }

    private async Task<ConvocadaNaPreAnaliseDeTeste> ConcluidaComPedidoAsync(string nome)
    {
        ConvocadaNaPreAnaliseDeTeste caso = await AssumidaComDoisDocumentosAsync(nome, permiteEnviarEmAnalise: false);
        Guid motivo = await IncluirMotivoAsync(caso);
        Guid exigencia = await ExigenciaAsync(caso.Candidata, caso.ConvocacaoId, DocumentoDeTodos);
        DateTimeOffset concluidaEm = await ConcluirAsync(
            caso, new { exigenciaId = exigencia, motivoId = motivo, explicacao = "Envie o documento de novo." });
        caso.Candidata.IrPara(concluidaEm.AddMinutes(1));
        return caso;
    }

    private async Task<ConvocadaNaPreAnaliseDeTeste> AssumidaComDoisDocumentosAsync(
        string nome = nameof(EnvioDepoisDaPreAnaliseTests), bool? permiteEnviarEmAnalise = null)
    {
        ConvocadaNaPreAnaliseDeTeste criado = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(fixture, nome, permiteEnviarEmAnalise,
            bancaDeAnalise: BancaDeAnalise(TipoDeBanca.AnaliseDocumental), ajustar: Preparar);
        ConvocadaNaPreAnaliseDeTeste caso = criado with
        {
            Avaliadora = await HabilitarAnalistaAsync(fixture, criado, TipoDeBanca.PreAnaliseDocumental),
        };
        using HttpResponseMessage salvo = await caso.Candidata.SalvarAsync(
            caso.ConvocacaoId, Habilitacao, Respostas(pesca: true), await ETagAsync(caso.Candidata, caso.ConvocacaoId));
        salvo.StatusCode.Should().Be(HttpStatusCode.OK, await salvo.Content.ReadAsStringAsync());
        await AnexarVerificadoAsync(caso.Candidata, caso.ConvocacaoId, DocumentoDaPerguntaFacultativa);
        await EnviarAsync(caso, pesca: true);
        await ConferirCriadoAsync(caso.AssumirAsync());
        return caso;
    }

    private static async Task ReabrirEConcluirAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        await ConferirCriadoAsync(ReabrirAsync(caso, (await LerCadastroAsync(caso)).ETag, caso.Candidata.Host));
        await ConferirNaBancaAsync(caso, pesca: false);
        await ConcluirAsync(caso);
    }

    // A banca que decide só recebe o cadastro depois do fim do envio.
    private async Task ConferirNaBancaDeAnaliseAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        await using AssuncaoPelaRotaDeTeste analista = await HabilitarAnalistaAsync(fixture, caso, TipoDeBanca.AnaliseDocumental);
        ConvocadaNaPreAnaliseDeTeste naAnalise = await NaBancaDeAnaliseAsync(caso, analista);
        caso.Candidata.IrPara(FimDoEnvio.AddDays(1));
        await ConferirCriadoAsync(naAnalise.AssumirAsync());

        await ConferirNaBancaAsync(naAnalise, pesca: false);
    }

    private static async Task<ConvocadaNaPreAnaliseDeTeste> NaBancaDeAnaliseAsync(
        ConvocadaNaPreAnaliseDeTeste caso, AssuncaoPelaRotaDeTeste analista)
    {
        Guid cadastro = await caso.Avaliadora.Cenario.EncaminharTambemAsync(caso.Convocado.Cadastro, analista.Cenario.Banca.BancaId);
        return caso with { Avaliadora = analista, Convocado = caso.Convocado with { Cadastro = cadastro } };
    }

    // Com «Sim», a banca vê a resposta e os dois documentos; com «Não», um documento e a resposta que dispensou o outro.
    private static async Task ConferirNaBancaAsync(ConvocadaNaPreAnaliseDeTeste caso, bool pesca)
    {
        JsonElement cadastro = (await LerCadastroAsync(caso)).Corpo;
        string[] documentos = pesca ? [DocumentoDeTodos, DocumentoDaPerguntaFacultativa] : [DocumentoDeTodos];

        cadastro.GetProperty("itens").EnumerateArray().Select(Documento)
            .Should().BeEquivalentTo(documentos.Select(static documento => ($"Documento {documento}", false)));
        (string?, bool)[] daPesca = [(Pesca, pesca)];
        cadastro.GetProperty("dadosDeclarados").EnumerateArray().SelectMany(static secao => secao.GetProperty("itens").EnumerateArray())
            .Select(Resposta).Should().Equal(pesca ? daPesca : []);
        cadastro.GetProperty("respostasQueDispensaram").EnumerateArray().Select(static linha => Resposta(linha.GetProperty("resposta")))
            .Should().Equal(pesca ? [] : daPesca);
    }

    private static (string? Nome, bool Indefinida) Documento(JsonElement item) =>
        (item.GetProperty("exigencia").GetProperty("nome").GetString(), item.GetProperty("indefinida").GetBoolean());

    private static (string? Dado, bool Valor) Resposta(JsonElement dado) =>
        (dado.GetProperty("dadoCodigo").GetString(), dado.GetProperty("valor").GetBoolean());

    private static async Task EnviarAsync(ConvocadaNaPreAnaliseDeTeste caso, bool pesca)
    {
        using HttpResponseMessage enviado = await caso.Candidata.EnviarFormularioAsync(
            caso.ConvocacaoId, Habilitacao, Respostas(pesca), await ETagAsync(caso.Candidata, caso.ConvocacaoId));
        enviado.StatusCode.Should().Be(HttpStatusCode.OK, await enviado.Content.ReadAsStringAsync());
    }

    private static object Respostas(bool pesca) => new { respostas = new Dictionary<string, bool> { [Pesca] = pesca } };

    private static async Task ConferirCriadoAsync(Task<HttpResponseMessage> pedido)
    {
        using HttpResponseMessage resposta = await pedido;
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static Task<IReadOnlyList<DocumentoConferido>> PrimeiraConferenciaAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        caso.Candidata.ConsultarAsync<IReadOnlyList<DocumentoConferido>>(async db =>
        {
            ConclusaoDaPreAnalise primeira = await db.Set<ConclusaoDaPreAnalise>().AsNoTracking().Include(static c => c.Documentos)
                .Where(c => c.AvaliacaoId == caso.Convocado.Cadastro).OrderBy(static c => c.Numero).FirstAsync();
            return [.. primeira.Documentos.Select(static documento => new DocumentoConferido(documento.ComprovanteId, documento.Conteudo.ParaBytes()))];
        });

    private static void Preparar(ProcessoSeletivo processo)
    {
        PedirDocumentoDaPesca(processo);
        EtapaProcesso preAnalise = processo.Etapas.Single(static etapa => etapa.Carater == CaraterEtapa.Conferencia);
        LevarParaAFaseDaChamada(preAnalise);
        // Quem passa pela pré-análise se decide pela modalidade da convocação, que não depende do que a pessoa respondeu.
        PublicoDasEtapasDeTeste.Declarar(processo, preAnalise, DadoDaModalidadeDaConvocacao);
    }

    // A banca de uma etapa lê as respostas dos formulários até a fase dela; a pré-análise acontece na fase do formulário que confere.
    private static void LevarParaAFaseDaChamada(EtapaProcesso preAnalise) => preAnalise.AtualizarDados(
        new IdentificacaoDaEtapa(preAnalise.Nome, preAnalise.Carater, preAnalise.TipoEtapa, preAnalise.Ordem, Habilitacao, preAnalise.Vinculos),
        new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).IsSuccess.Should().BeTrue();

    // O documento da pesca é da etapa que decide; a pré-análise o confere porque o formulário dela o pede.
    private static void PedirDocumentoDaPesca(ProcessoSeletivo processo)
    {
        Guid fase = processo.CronogramaFases.Single(static f => f.Chave.Valor == FaseDaChamada).Id;
        Guid etapa = processo.Etapas.Single(static e => e.Bancas.Any(static b => b.Tipo.Codigo == TipoDeBanca.AnaliseDocumental)).Id;
        DadoColetado pesca = DadoColetadoDeTeste.Coletando(Pesca, 1).ComRotulo("Você é pescador artesanal?")
            .ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).Construir();
        processo.DefinirDadosColetados(FormulariosDoProcessoDeTeste.Codigo(Habilitacao), [pesca], CatalogoComAModalidadeDaConvocacao)
            .IsSuccess.Should().BeTrue();
        DocumentoExigido daPesca = Exigencia(
            fase, DocumentoDaPerguntaFacultativa, [Condicao(Pesca, Operador.Igual, true)], etapaId: etapa);
        processo.DefinirDocumentosExigidos([
            RegraDeComprovacao.CriarRegraDeDocumento(Exigencia(fase, DocumentoDeTodos, []), 0).Value!,
            RegraDeComprovacao.CriarRegraDeDocumento(daPesca, 1).Value!]).IsSuccess.Should().BeTrue();
    }

    /// <summary>De que envio veio o documento conferido e o conteúdo cifrado que a conclusão guardou.</summary>
    private sealed record DocumentoConferido(Guid ComprovanteId, byte[] Conteudo);
}

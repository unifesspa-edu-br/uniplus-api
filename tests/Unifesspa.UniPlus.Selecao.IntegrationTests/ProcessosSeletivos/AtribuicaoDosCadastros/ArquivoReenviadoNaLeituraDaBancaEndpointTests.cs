namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComHabilitacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.PreAnalisePelaRotaDeTeste;

/// <summary>A leitura das bancas após a troca de arquivo usado por dois documentos. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ArquivoReenviadoNaLeituraDaBancaEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A troca do arquivo pedido em outro documento aparece nas duas bancas")]
    public async Task Ler_ArquivoCompartilhadoReenviado_MarcaOsDoisDocumentosNasDuasBancas()
    {
        await using ConvocadaNaPreAnaliseDeTeste criado = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(ArquivoReenviadoNaLeituraDaBancaEndpointTests), permiteEnviarEmAnalise: true,
            bancaDeAnalise: BancaDeAnalise(TipoDeBanca.AnaliseDocumental), ajustar: PrepararProcesso);
        await using AssuncaoPelaRotaDeTeste avaliadora = await HabilitarAnalistaAsync(fixture, criado, TipoDeBanca.PreAnaliseDocumental);
        ConvocadaNaPreAnaliseDeTeste caso = criado with { Avaliadora = avaliadora };
        await PrepararEConcluirAsync(caso);
        JsonElement antes = (await LerCadastroAsync(caso)).Corpo;
        ConferirDocumentos(antes, caso.Candidata.Processo, false);
        await TrocarEEnviarAsync(caso, antes);
        ConferirDocumentos((await LerCadastroAsync(caso)).Corpo, caso.Candidata.Processo, true);
        await ConferirNaAnaliseAsync(caso);
    }

    private static void PrepararProcesso(ProcessoSeletivo processo)
    {
        Guid fase = processo.CronogramaFases.Single(static f => f.Chave.Valor == FaseDaChamada).Id;
        Guid etapa = processo.Etapas.Single(static e => e.Bancas.Any(static b => b.Tipo.Codigo == TipoDeBanca.AnaliseDocumental)).Id;
        DocumentoExigido recebe = Exigencia(fase, DocumentoDeTodos, [], etapaId: etapa);
        DocumentoExigido usa = Exigencia(fase, DocumentoDeTodos, [], arquivoDe: recebe, etapaId: etapa);
        processo.DefinirDocumentosExigidos([
            RegraDeComprovacao.CriarRegraDeDocumento(recebe, 0).Value!,
            RegraDeComprovacao.CriarRegraDeDocumento(usa, 1).Value!]).IsSuccess.Should().BeTrue();
        EtapaProcesso preAnalise = processo.Etapas.Single(static e => e.Carater == CaraterEtapa.Conferencia);
        preAnalise.AtualizarDados(new IdentificacaoDaEtapa(preAnalise.Nome, preAnalise.Carater, preAnalise.TipoEtapa,
            preAnalise.Ordem, Habilitacao, preAnalise.Vinculos), new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null))
            .IsSuccess.Should().BeTrue();
        PublicoDasEtapasDeTeste.Declarar(processo, preAnalise, DadoDaModalidadeDaConvocacao);
    }

    private static async Task PrepararEConcluirAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        Guid motivo = await IncluirMotivoAsync(caso);
        await EnviarAsync(caso);
        using HttpResponseMessage assumido = await caso.AssumirAsync();
        assumido.StatusCode.Should().Be(HttpStatusCode.Created, await assumido.Content.ReadAsStringAsync());
        Guid exigencia = QueUsa(caso.Candidata.Processo);
        object pedido = new { exigenciaId = exigencia, motivoId = motivo, explicacao = "Envie o documento novamente." };
        DateTimeOffset conclusao = await ConcluirAsync(caso, pedido);
        caso.Candidata.IrPara(conclusao.AddMinutes(1));
    }

    private static async Task TrocarEEnviarAsync(ConvocadaNaPreAnaliseDeTeste caso, JsonElement cadastro)
    {
        JsonElement recebe = Item(cadastro, QueRecebe(caso.Candidata.Processo));
        Guid antigo = recebe.GetProperty("arquivos").EnumerateArray().Single().GetProperty("arquivoId").GetGuid();
        using HttpResponseMessage removido = await caso.Candidata.RemoverArquivoAsync(caso.ConvocacaoId, Habilitacao, antigo);
        removido.IsSuccessStatusCode.Should().BeTrue(await removido.Content.ReadAsStringAsync());
        await AnexarVerificadoAsync(caso.Candidata, caso.ConvocacaoId, DocumentoDeTodos, conteudo: 'b');
        await EnviarAceitoAsync(caso.Candidata, caso.ConvocacaoId, await ETagAsync(caso.Candidata, caso.ConvocacaoId));
    }

    private async Task ConferirNaAnaliseAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        await using AssuncaoPelaRotaDeTeste analista = await HabilitarAnalistaAsync(fixture, caso, TipoDeBanca.AnaliseDocumental);
        Guid cadastro = await caso.Avaliadora.Cenario.EncaminharTambemAsync(caso.Convocado.Cadastro, analista.Cenario.Banca.BancaId);
        ConvocadaNaPreAnaliseDeTeste naAnalise = caso with { Avaliadora = analista, Convocado = caso.Convocado with { Cadastro = cadastro } };
        caso.Candidata.IrPara(FimDoEnvio.AddDays(1));
        using HttpResponseMessage assumido = await naAnalise.AssumirAsync();
        assumido.StatusCode.Should().Be(HttpStatusCode.Created, await assumido.Content.ReadAsStringAsync());
        ConferirDocumentos((await LerCadastroAsync(naAnalise)).Corpo, caso.Candidata.Processo, true);
    }

    private static void ConferirDocumentos(JsonElement cadastro, ProcessoSeletivo processo, bool reenviado)
    {
        JsonElement[] itens = [.. cadastro.GetProperty("itens").EnumerateArray()];
        itens.Should().HaveCount(2);
        JsonElement recebe = Item(cadastro, QueRecebe(processo));
        JsonElement usa = Item(cadastro, QueUsa(processo));
        recebe.GetProperty("arquivoReenviado").GetBoolean().Should().Be(reenviado);
        usa.GetProperty("arquivoReenviado").GetBoolean().Should().Be(reenviado);
        recebe.TryGetProperty("pedidosDeReenvio", out _).Should().BeFalse();
        usa.GetProperty("pedidosDeReenvio").GetArrayLength().Should().Be(1);
    }

    private static JsonElement Item(JsonElement cadastro, Guid exigencia) => cadastro.GetProperty("itens").EnumerateArray()
        .Single(item => item.GetProperty("exigencia").GetProperty("id").GetGuid() == exigencia);

    private static Guid QueRecebe(ProcessoSeletivo processo) =>
        processo.DocumentosExigidos.Single(static documento => documento.ExigenciaDeEnvioChave is null).Id;

    private static Guid QueUsa(ProcessoSeletivo processo) =>
        processo.DocumentosExigidos.Single(static documento => documento.ExigenciaDeEnvioChave is not null).Id;
}

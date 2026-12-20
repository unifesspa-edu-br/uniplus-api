namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class RetificacaoAposAtualizacao
{
    internal static async Task ConferirAnaliseAsync(HttpClient cliente, Guid processo)
    {
        using HttpRequestMessage pedido = await PedidoDeAnaliseDeTeste.PedidoAsync(cliente, processo);
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.analise-da-retificacao.v1+json");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    internal static async Task ConferirEnvioAsync(HttpClient cliente, IServiceProvider servicos, Guid processo, bool calendarioAntigo)
    {
        Guid documento = await CriarDocumentoAsync(servicos, processo);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(documento, DateOnly.FromDateTime(InstanteDoRetrato.Valor.UtcDateTime));
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        await DeclararPublicoEModalidadesAsync(servicos, processo, configuracao);
        AjustarImportacaoDoInep(configuracao);
        corpo["configuracao"] = configuracao;
        await PrepararMotivoFavoravelAsync(servicos, corpo);
        if (calendarioAntigo)
        {
            await ConferirRecusaECadastrarCalendarioAsync(cliente, servicos, processo, corpo);
        }
        await TrocaDoRemanejamentoNoRetrato.ConferirEPrepararAsync(cliente, processo, corpo);
        await ConferirEnvioComMotivoFavoravelAsync(cliente, servicos, processo, corpo);
    }

    private static void AjustarImportacaoDoInep(JsonObject configuracao)
    {
        JsonArray fases = configuracao["cronograma"]!["fases"]!.AsArray();
        JsonNode inscricao = fases.Single(fase => fase!["tipoFaseCodigo"]!.GetValue<string>() == "INSCRICAO")!;
        JsonNode homologacao = fases.Single(fase => fase!["tipoFaseCodigo"]!.GetValue<string>() == "HOMOLOGACAO_INSCRICOES")!;
        JsonNode classificacao = fases.Single(fase => fase!["tipoFaseCodigo"]!.GetValue<string>() == "CLASSIFICACAO")!;
        DateTimeOffset fimDaInscricao = inscricao["fim"]!.GetValue<DateTimeOffset>();
        DateTimeOffset inicioDaHomologacao = homologacao["inicio"]!.GetValue<DateTimeOffset>();
        classificacao["inicio"] = fimDaInscricao.AddSeconds(1).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.ffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        classificacao["fim"] = inicioDaHomologacao.AddSeconds(-1).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.ffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task ConferirEnvioComMotivoFavoravelAsync(HttpClient cliente, IServiceProvider servicos, Guid processo, JsonObject corpo)
    {
        JsonObject semMotivo = corpo.DeepClone().AsObject();
        semMotivo["configuracao"]!["motivosDeDecisao"]!.AsArray().RemoveAt(semMotivo["configuracao"]!["motivosDeDecisao"]!.AsArray().Count - 1);
        await ConferirRecusaSemMotivoFavoravelAsync(cliente, servicos, processo, semMotivo);
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.ETag.Should().NotBeNull();
        await TrocaDoRemanejamentoNoRetrato.ConferirVersaoAsync(servicos, processo);
        await MudancaDoPreenchimentoPublicado.ConferirAsync(cliente, servicos, processo);
    }

    private static async Task PrepararMotivoFavoravelAsync(IServiceProvider servicos, JsonObject corpo)
    {
        await MotivosDaHomologacaoSemeados.NoCadastroAsync(servicos, MotivosDaHomologacaoDeTeste.CodigoFavoravel);
        IncluirMotivoFavoravel(corpo["configuracao"]!.AsObject());
    }

    private static async Task ConferirRecusaECadastrarCalendarioAsync(HttpClient cliente, IServiceProvider servicos, Guid processo, JsonObject corpo)
    {
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonNode erro = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!;
        erro["code"]!.GetValue<string>().Should().Be("uniplus.selecao.calendario_vigente.cobertura_nao_declarada");
        await CadastrarCalendarioComCoberturaAsync(servicos);
    }

    private static async Task CadastrarCalendarioComCoberturaAsync(IServiceProvider servicos)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        CalendarioDiasUteis anterior = await banco.CalendariosDiasUteis.Include(c => c.DiasNaoUteis).SingleAsync(c => c.Vigente);
        anterior.Cobertura.Should().BeNull();
        DiaNaoUtilCriacao[] dias = [.. anterior.DiasNaoUteis.Select(d => new DiaNaoUtilCriacao(d.Abrangencia.Codigo(), d.MunicipioIbge, d.MunicipioNome, d.MunicipioUf, d.Data, d.Descricao, d.Uf))];
        Result<CalendarioDiasUteis> criacao = CalendarioDiasUteis.Criar("Calendário com cobertura 2026-2027", new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31), dias);
        criacao.IsSuccess.Should().BeTrue();
        CalendarioDiasUteis novo = criacao.Value!;
        novo.MarcarVigente().IsSuccess.Should().BeTrue();
        anterior.MarcarNaoVigente();
        banco.CalendariosDiasUteis.Add(novo);
        await banco.SaveChangesAsync();
    }

    private static async Task DeclararPublicoEModalidadesAsync(IServiceProvider servicos, Guid processoId, JsonObject configuracao)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        ProcessoSeletivo processo = (await escopo.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>().ObterComConfiguracaoAsync(processoId))!;
        FasesIniciadas iniciadas = await escopo.ServiceProvider.GetRequiredService<IFasesIniciadasDoProcesso>().ObterAsync(processoId, escopo.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow());
        string[] modalidades = [.. processo.DistribuicaoVagas.SelectMany(o => o.Modalidades).Select(m => m.Codigo).Distinct(StringComparer.Ordinal)];
        foreach (JsonNode? fase in configuracao["cronograma"]!["fases"]!.AsArray())
        {
            DeclararPublicoDaFase(configuracao, fase!, processo, iniciadas, modalidades);
        }
    }

    private static void DeclararPublicoDaFase(JsonObject configuracao, JsonNode fase, ProcessoSeletivo processo, FasesIniciadas iniciadas, string[] modalidades)
    {
        FaseCronograma origem = processo.CronogramaFases.Single(f => f.Chave.Valor == fase["chave"]!.GetValue<string>());
        if (iniciadas.Contem(origem.TipoFaseOrigemId))
        {
            return;
        }
        FaseCronograma resultadoFinal = processo.CronogramaFases.Single(f => f.Codigo == "RESULTADO_FINAL");
        DeclararBancas(fase["bancasRequeridas"]?.AsArray(), modalidades);
        foreach (JsonNode? etapa in configuracao["etapas"]!.AsArray().Where(e => processo.Etapas.Any(t => t.Chave.Valor == e!["chave"]!.GetValue<string>() && t.FaseCodigo == origem.Codigo)))
        {
            DeclararEtapa(etapa!, modalidades, origem.Ordem < resultadoFinal.Ordem ? "MODALIDADE" : "MODALIDADE_CONVOCACAO");
        }
    }

    private static void DeclararEtapa(JsonNode etapa, string[] modalidades, string dadoDaModalidade)
    {
        etapa["condicaoDoPublico"] = new JsonArray([.. modalidades.Select(c => (JsonNode?)new JsonArray(new JsonObject { ["codigoDoDado"] = dadoDaModalidade, ["operador"] = "IGUAL", ["valor"] = c }))]);
        DeclararBancas(etapa["bancas"]?.AsArray(), modalidades);
    }

    private static void DeclararBancas(JsonArray? bancas, string[] modalidades)
    {
        foreach (JsonNode? banca in bancas ?? [])
            banca!["modalidadesDaConvocacao"] = new JsonArray([.. modalidades.Select(c => (JsonNode?)JsonValue.Create(c))]);
    }

    private static async Task ConferirRecusaSemMotivoFavoravelAsync(HttpClient cliente, IServiceProvider servicos, Guid processo, JsonObject corpo)
    {
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        (int Versoes, int Atos, int Motivos) contagens = await ContarRegistrosAsync(servicos, processo);
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("cobertura_insuficiente");
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(atual, original).Should().BeTrue();
        etagAtual.Should().Be(etag);
        (await ContarRegistrosAsync(servicos, processo)).Should().Be(contagens);
    }

    internal static async Task<(int Versoes, int Atos, int Motivos)> ContarRegistrosAsync(IServiceProvider servicos, Guid processo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        int versoes = await banco.VersoesConfiguracao.CountAsync(v => v.ProcessoSeletivoId == processo);
        int atos = await banco.AtosDoProcesso.CountAsync(a => a.ProcessoSeletivoId == processo);
        int motivos = await banco.MotivosDeDecisaoDoProcesso.CountAsync(m => m.ProcessoSeletivoId == processo);
        return (versoes, atos, motivos);
    }

    private static void IncluirMotivoFavoravel(JsonObject configuracao)
    {
        JsonNode fase = configuracao["cronograma"]!["fases"]!.AsArray().Single(item => item!["regraDeHomologacao"] is not null)!;
        configuracao["motivosDeDecisao"]!.AsArray().Add(new JsonObject
        {
            ["faseChave"] = fase["chave"]!.GetValue<string>(),
            ["tipoDeDecisaoCodigo"] = "HOMOLOGACAO_DAS_INSCRICOES",
            ["codigo"] = MotivosDaHomologacaoDeTeste.CodigoFavoravel,
            ["justificativaDaInclusao"] = "Inclusão prevista na retificação.",
        });
    }

    internal static async Task<Guid> CriarDocumentoAsync(IServiceProvider servicos, Guid processo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TimeProvider relogio = escopo.ServiceProvider.GetRequiredService<TimeProvider>();
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processo, FinalidadeDoDocumento.DocumentoDoEdital,
            "edital.pdf", TiposDeMidiaDeArquivo.Pdf, relogio, TimeSpan.FromMinutes(15)).Value!;
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(2048, new string('a', 64), relogio).IsSuccess.Should().BeTrue();
        await banco.DocumentosAPublicar.AddAsync(documento);
        await banco.SaveChangesAsync();
        return documento.Id;
    }
}

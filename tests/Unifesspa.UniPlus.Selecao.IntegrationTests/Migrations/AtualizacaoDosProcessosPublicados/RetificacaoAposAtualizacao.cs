namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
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
    internal static string RetirarFaseDeHomologacao(JsonObject configuracao)
    {
        JsonArray fases = configuracao["cronograma"]!["fases"]!.AsArray();
        JsonNode fase = fases.Single(item => item!["tipoFaseCodigo"]!.GetValue<string>() == "HOMOLOGACAO_INSCRICOES")!;
        string chave = fase["chave"]!.GetValue<string>();
        fases.Remove(fase);
        foreach (string nome in new[] { "etapas", "formularios", "motivosDeDecisao" })
            RetirarItensDaFase(configuracao[nome]?.AsArray(), chave);
        JsonObject anterior = configuracao["ordemDeRemanejamento"]!.AsObject();
        configuracao["preenchimentoDasVagas"] = TrocaDoRemanejamentoNoRetrato.CriarPreenchimento(anterior);
        configuracao.Remove("ordemDeRemanejamento");
        return chave;
    }

    private static void RetirarItensDaFase(JsonArray? itens, string chave)
    {
        if (itens is null) return;
        foreach (JsonNode? item in itens.Where(item => item?["faseChave"]?.GetValue<string>() == chave).ToArray())
            itens.Remove(item);
    }

    internal static async Task<JsonObject> PrepararSemCicloAsync(HttpClient cliente, IServiceProvider servicos, Guid processo)
    {
        Guid documento = await CriarDocumentoAsync(servicos, processo);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(documento, DateOnly.FromDateTime(InstanteDoRetrato.Valor.UtcDateTime));
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        await DeclararPublicoEModalidadesAsync(servicos, processo, configuracao);
        AjustarImportacaoDoInep(configuracao);
        corpo["configuracao"] = configuracao;
        await PrepararMotivoFavoravelAsync(servicos, corpo);
        await CadastrarCalendarioComCoberturaAsync(servicos);
        return corpo;
    }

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
        await PrepararRecursoDaHomologacaoAsync(servicos, configuracao);
        corpo["configuracao"] = configuracao;
        await PrepararMotivoFavoravelAsync(servicos, corpo);
        if (calendarioAntigo)
        {
            await ConferirRecusaECadastrarCalendarioAsync(cliente, servicos, processo, corpo);
        }
        await TrocaDoRemanejamentoNoRetrato.ConferirEPrepararAsync(cliente, processo, corpo);
        await ConferirEnvioComMotivoFavoravelAsync(cliente, servicos, processo, corpo);
    }

    private static async Task PrepararRecursoDaHomologacaoAsync(IServiceProvider servicos, JsonObject configuracao)
    {
        await CadastrarDadoDoRecursoAsync(servicos);
        CompletarRecursoDaHomologacao(configuracao);
    }

    private static void CompletarRecursoDaHomologacao(JsonObject configuracao)
    {
        JsonArray fases = configuracao["cronograma"]!["fases"]!.AsArray();
        JsonNode antiga = fases.Single(f => f!["regraDeHomologacao"] is not null)!;
        JsonNode resultado = fases.Single(f => f!["tipoFaseCodigo"]!.GetValue<string>() == "RESULTADO_FINAL")!;
        JsonNode homologacao = SubstituirHomologacao(configuracao, fases, antiga);
        CompletarCiclo(configuracao, homologacao, resultado);
    }

    internal static async Task CompletarFasePublicadaAsync(IServiceProvider servicos, JsonObject configuracao)
    {
        await CadastrarDadoDoRecursoAsync(servicos);
        JsonArray fases = configuracao["cronograma"]!["fases"]!.AsArray();
        CompletarCiclo(configuracao, fases.Single(f => f!["regraDeHomologacao"] is not null)!,
            fases.Single(f => f!["tipoFaseCodigo"]!.GetValue<string>() == "RESULTADO_FINAL")!);
    }

    private static void CompletarCiclo(JsonObject configuracao, JsonNode homologacao, JsonNode resultado)
    {
        AcrescentarPreliminar(homologacao);
        JsonObject recurso = resultado["regraRecurso"]!.DeepClone().AsObject();
        recurso["publicacaoDeReferenciaAtoCodigo"] = homologacao["regraDeHomologacao"]!["resultadoAtoCodigo"]!.DeepClone();
        recurso["formularioCodigo"] = "RECURSO_HOMOLOGACAO";
        recurso["procedimentosDeRecurso"] = new JsonArray(new JsonObject { ["tipoDeDecisao"] = "HOMOLOGACAO_DAS_INSCRICOES", ["regra"] = new JsonObject { ["codigo"] = "PROCEDIMENTO_RECURSO_RECORRECAO", ["versao"] = "v1" } });
        homologacao["regraRecurso"] = recurso;
        AcrescentarFormularioEBanca(configuracao, homologacao, resultado);
    }

    private static void AcrescentarPreliminar(JsonNode homologacao)
    {
        JsonArray publicacoes = homologacao["publicacoesPrevistas"]!.AsArray();
        JsonObject preliminar = publicacoes.Single(p => p!["papel"]!.GetValue<string>() == "DEFINITIVO")!.DeepClone().AsObject();
        preliminar["papel"] = "PRELIMINAR";
        publicacoes.Add(preliminar);
    }

    private static JsonNode SubstituirHomologacao(JsonObject configuracao, JsonArray fases, JsonNode antiga)
    {
        string chave = antiga["chave"]!.GetValue<string>();
        string novaChave = ChavesDaHomologacao.Nova(configuracao, chave);
        JsonNode nova = antiga.DeepClone();
        nova["chave"] = novaChave;
        int posicao = fases.IndexOf(antiga);
        fases.RemoveAt(posicao);
        fases.Insert(posicao, nova);
        RetirarItensDaFase(configuracao["formularios"]?.AsArray(), chave);
        foreach (string nome in new[] { "etapas", "motivosDeDecisao" })
            CopiarItensDaFase(configuracao[nome]?.AsArray(), chave, novaChave, nova);
        ChavesDaHomologacao.Renovar(configuracao, nova, chave, novaChave);
        return nova;
    }

    private static void CopiarItensDaFase(JsonArray? itens, string chave, string novaChave, JsonNode nova)
    {
        if (itens is null) return;
        foreach (JsonNode item in itens.Where(item => item?["faseChave"]?.GetValue<string>() == chave).ToArray()!)
        {
            JsonNode copia = item.DeepClone();
            copia["faseChave"] = novaChave;
            if (copia["tipoDeDecisaoCodigo"] is not null)
                copia["justificativaDaInclusao"] = "Inclusão prevista na retificação.";
            int posicao = itens.IndexOf(item);
            itens.RemoveAt(posicao);
            itens.Insert(posicao, copia);
        }
    }

    private static void AcrescentarFormularioEBanca(JsonObject configuracao, JsonNode homologacao, JsonNode resultado)
    {
        JsonArray formularios = configuracao["formularios"]!.AsArray();
        string codigo = resultado["regraRecurso"]!["formularioCodigo"]!.GetValue<string>();
        JsonObject formulario = formularios.Single(f => f!["codigo"]!.GetValue<string>() == codigo)!.DeepClone().AsObject();
        formulario["codigo"] = "RECURSO_HOMOLOGACAO";
        formulario["itens"]!.AsArray()[0]!["codigoDoDado"] = "JUSTIFICATIVA_RECURSO_HOMOLOGACAO";
        formulario["faseChave"] = homologacao["chave"]!.DeepClone();
        formulario.Remove("inicioDoEnvio");
        formulario.Remove("fimDoEnvio");
        formularios.Add(formulario);
        JsonObject banca = resultado["bancasRequeridas"]!.AsArray().Single(b => b!["tipoBancaCodigo"]!.GetValue<string>() == "BANCA_ANALISE_RECURSOS")!.DeepClone().AsObject();
        banca["chave"] = ChavesDaHomologacao.Nova(configuracao, "banca_recurso_homologacao");
        homologacao["bancasRequeridas"]!.AsArray().Add(banca);
    }

    private static async Task CadastrarDadoDoRecursoAsync(IServiceProvider servicos)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        const string codigo = "JUSTIFICATIVA_RECURSO_HOMOLOGACAO";
        if (await banco.DadosCandidato.AnyAsync(dado => dado.Codigo == codigo)) return;
        banco.DadosCandidato.Add(CriarDadoDoRecurso(codigo));
        await banco.SaveChangesAsync();
    }

    private static DadoCandidato CriarDadoDoRecurso(string codigo)
    {
        Result<DadoCandidato> criacao = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, "Justificativa do recurso", "Fundamentação fictícia do recurso."),
            new DefinicaoDoDado(TipoDoDado.Texto, QuantidadeDeValores.ValorUnico, null, FormatoTexto.Livre, "HOMOLOGACAO_INSCRICOES",
                EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, "Análise do recurso", HipoteseLegalTratamento.CumprimentoObrigacaoLegal));
        criacao.IsSuccess.Should().BeTrue();
        DadoCandidato dado = criacao.Value!;
        dado.SolicitarAprovacaoDaProtecao("solicitante-ficticio", InstanteDoRetrato.Valor.AddDays(-1)).IsSuccess.Should().BeTrue();
        dado.AprovarProtecao("aprovador-ficticio", InstanteDoRetrato.Valor).IsSuccess.Should().BeTrue();
        return dado;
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
        (JsonObject anterior, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        int numeroAnterior = await NumeroDaVersaoAtualAsync(servicos, processo);
        JsonObject semMotivo = corpo.DeepClone().AsObject();
        semMotivo["configuracao"]!["motivosDeDecisao"]!.AsArray().RemoveAt(semMotivo["configuracao"]!["motivosDeDecisao"]!.AsArray().Count - 1);
        await ConferirRecusaSemMotivoFavoravelAsync(cliente, servicos, processo, semMotivo);
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.ETag.Should().NotBeNull();
        await TrocaDoRemanejamentoNoRetrato.ConferirVersaoAsync(servicos, processo);
        await PreenchimentoDaRetificacao.ConferirExportacoesAsync(cliente, processo, numeroAnterior, anterior, corpo["configuracao"]!.AsObject());
        await ConferirHomologacaoGravadaAsync(cliente, processo, anterior, corpo["configuracao"]!.AsObject());
        await MudancaDoPreenchimentoPublicado.ConferirAsync(cliente, servicos, processo);
    }

    private static async Task<int> NumeroDaVersaoAtualAsync(IServiceProvider servicos, Guid processo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await banco.VersoesConfiguracao.Where(item => item.ProcessoSeletivoId == processo)
            .MaxAsync(item => item.NumeroVersao);
    }

    private static async Task ConferirHomologacaoGravadaAsync(HttpClient cliente, Guid processo, JsonObject anterior, JsonObject enviada)
    {
        string chaveAntiga = FaseDeHomologacao(anterior)["chave"]!.GetValue<string>();
        JsonNode nova = FaseDeHomologacao(enviada);
        string chaveNova = nova["chave"]!.GetValue<string>();
        (JsonObject gravada, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonArray fases = gravada["cronograma"]!["fases"]!.AsArray();
        fases.Should().NotContain(f => f!["chave"]!.GetValue<string>() == chaveAntiga);
        JsonNode fase = fases.Single(f => f!["chave"]!.GetValue<string>() == chaveNova)!;
        fase["regraDeHomologacao"].Should().NotBeNull();
        fase["regraRecurso"].Should().NotBeNull();
        JsonNode.DeepEquals(ComparacaoDeDocumentos.SemRotulos(fase["regraDeHomologacao"]), ComparacaoDeDocumentos.SemRotulos(nova["regraDeHomologacao"])).Should().BeTrue($"gravada: {fase["regraDeHomologacao"]} | enviada: {nova["regraDeHomologacao"]}");
        JsonNode.DeepEquals(ComparacaoDeDocumentos.SemRotulos(fase["regraRecurso"]), ComparacaoDeDocumentos.SemRotulos(nova["regraRecurso"])).Should().BeTrue($"gravada: {fase["regraRecurso"]} | enviada: {nova["regraRecurso"]}");
        ConferirPublicacoesDaHomologacao(fase);
    }

    private static JsonNode FaseDeHomologacao(JsonObject configuracao) => configuracao["cronograma"]!["fases"]!.AsArray()
        .Single(f => f!["regraDeHomologacao"] is not null)!;

    private static void ConferirPublicacoesDaHomologacao(JsonNode fase)
    {
        string ato = fase["regraDeHomologacao"]!["resultadoAtoCodigo"]!.GetValue<string>();
        JsonArray publicacoes = fase["publicacoesPrevistas"]!.AsArray();
        publicacoes.Should().Contain(p => p!["papel"]!.GetValue<string>() == "PRELIMINAR" && p["atoCodigo"]!.GetValue<string>() == ato);
        publicacoes.Should().Contain(p => p!["papel"]!.GetValue<string>() == "DEFINITIVO" && p["atoCodigo"]!.GetValue<string>() == ato);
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

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

[Collection(CascadingCollection.Name)]
public sealed class DeclaracoesDoRecursoNaVersaoEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Publicar_DeclaracoesOpcionais_ExportaOsValoresInformados(bool declarar)
    {
        (HttpClient cliente, Guid processo) = await PublicarAsync(declarar);
        using (cliente)
        {
            (JsonObject documento, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            Conferir(documento, declarar ? false : null, declarar ? "SEM_PREFERENCIA" : null);
        }
    }

    [Fact]
    public async Task Retificar_SemDeclaracoesDoRecurso_MantemChavesAusentes()
    {
        (HttpClient cliente, Guid processo) = await PublicarAsync(false);
        using (cliente)
        {
            (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            ConferirAusencia(configuracao);
            RetificacaoDeProcessoPublicadoDeTeste.MudarOFimDaPrimeiraFase(configuracao, 1);
            Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
            using HttpResponseMessage resposta = await RetificacaoDeProcessoPublicadoDeTeste.EnviarComAConfiguracaoAsync(cliente, processo, documento, configuracao);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
            (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            ConferirAusencia(atual);
        }
    }

    private static void ConferirAusencia(JsonObject configuracao)
    {
        string[] campos = ["criterioDeAtribuicaoDoRecurso", "presidenciaPodeRedesignarAnalise", "presidenciaPodeRedesignarRecurso", "bancaQueJulgaORecurso"];
        JsonObject[] bancasDeFase = configuracao["cronograma"]!["fases"]!.AsArray().SelectMany(fase => fase!["bancasRequeridas"]?.AsArray() ?? []).Select(banca => banca!.AsObject()).ToArray();
        JsonObject[] bancasDeEtapa = configuracao["etapas"]!.AsArray().SelectMany(etapa => etapa!["bancas"]?.AsArray() ?? []).Select(banca => banca!.AsObject()).ToArray();
        JsonObject[] bancas = [.. bancasDeFase, .. bancasDeEtapa];
        bancas.Should().NotBeEmpty();
        foreach (JsonObject banca in bancas)
            foreach (string campo in campos) banca.ContainsKey(campo).Should().BeFalse();
        configuracao["identificacao"]!.AsObject().ContainsKey("tipoDeAtoDeReferenciaDaAnalise").Should().BeFalse();
    }

    [Fact]
    public async Task Retificar_DeclaracoesIncluidasTrocadasERetiradas_ExportaCadaVersao()
    {
        (HttpClient cliente, Guid processo) = await PublicarAsync(false, BancaDedicadaSemVotacao);
        using (cliente)
        {
            await RetificarAsync(cliente, processo, false, "SEM_PREFERENCIA", "002/2026");
            await RetificarAsync(cliente, processo, true, "SOMENTE_OUTRO_AVALIADOR", "003/2026");
            await RetificarAsync(cliente, processo, null, null, "004/2026");
        }
    }

    [Fact]
    public async Task Retificar_ReferenciaAConvocacaoSemConvocacaoPublicada_Aceita()
    {
        await TiposDeAtoSeeder.SemearTipoAsync(fixture.Factory.Services, "CONVOCACAO", unicoPorObjeto: false, congela: false);
        (HttpClient cliente, Guid processo) = await PublicarAsync(false);
        using (cliente)
        {
            (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            configuracao["identificacao"]!["tipoDeAtoDeReferenciaDaAnalise"] = "CONVOCACAO";
            Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
            using HttpResponseMessage resposta = await RetificacaoDeProcessoPublicadoDeTeste.EnviarComAConfiguracaoAsync(cliente, processo, documento, configuracao);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
            (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            ((string?)atual["identificacao"]!["tipoDeAtoDeReferenciaDaAnalise"]).Should().Be("CONVOCACAO");
        }
    }

    [Fact]
    public async Task Retificar_QuemAvaliouComImpedimentoEVotacao_RecusaComOsCodigos()
    {
        (HttpClient cliente, Guid processo) = await PublicarAsync(false);
        using (cliente)
        {
            (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            JsonObject banca = BancaDedicada(configuracao);
            banca["criterioDeAtribuicaoDoRecurso"] = "QUEM_AVALIOU";
            banca["impedeQuemAvaliouDeJulgarORecurso"] = true;
            Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
            using HttpResponseMessage resposta = await RetificacaoDeProcessoPublicadoDeTeste.EnviarComAConfiguracaoAsync(cliente, processo, documento, configuracao);
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
            ConferirErrosDeQuemAvaliou(corpo);
        }
    }

    private static void ConferirErrosDeQuemAvaliou(string corpo)
    {
        JsonArray erros = JsonNode.Parse(corpo)!["errors"]!.AsArray();
        erros.Select(erro => erro!["code"]!.GetValue<string>()).Should().Contain("uniplus.selecao.banca.quem_avaliou_com_impedimento");
        erros.Select(erro => erro!["code"]!.GetValue<string>()).Should().Contain("uniplus.selecao.banca.quem_avaliou_sem_decisao_de_uma_pessoa");
    }

    [Theory]
    [InlineData(BancaQueJulgaORecurso.PropriaBanca, "PROPRIA_BANCA", "OUTRA_BANCA_DA_ANALISE")]
    [InlineData(BancaQueJulgaORecurso.OutraBancaDaAnalise, "OUTRA_BANCA_DA_ANALISE", "PROPRIA_BANCA")]
    public async Task Retificar_BancaQueJulgaORecurso_ExportaTrocaERetirada(
        BancaQueJulgaORecurso julgamento, string publicado, string trocado)
    {
        (HttpClient cliente, Guid processo) = await PublicarAsync(false, p => DeclararBancaDaEtapa(p, julgamento), escolherMotivoDaAnalise: true);
        using (cliente)
        {
            (JsonObject versao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            ((string?)BancaDaEtapa(versao)["bancaQueJulgaORecurso"]).Should().Be(publicado);
            await RetificarJulgamentoAsync(cliente, processo, trocado, "002/2026");
            await RetificarJulgamentoAsync(cliente, processo, null, "003/2026");
        }
    }

    [Fact]
    public async Task Retificar_DuasBancasComImpedimentoEOutraBanca_ExportaDeclaracoes()
    {
        (HttpClient cliente, Guid processo) = await PublicarAsync(false, DuasBancasSemDedicada);
        using (cliente)
        {
            (JsonObject versao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            ConferirDuasBancas(versao, "OUTRA_BANCA_DA_ANALISE");
            foreach (JsonNode? banca in Bancas(versao)) banca!["bancaQueJulgaORecurso"] = "PROPRIA_BANCA";
            Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
            using HttpResponseMessage resposta = await RetificacaoDeProcessoPublicadoDeTeste.EnviarComAConfiguracaoAsync(cliente, processo, documento, versao);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
            (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            ConferirDuasBancas(atual, "PROPRIA_BANCA");
        }
    }

    [Theory]
    [InlineData("dedicada", "bancaQueJulgaORecurso", "PROPRIA_BANCA", "uniplus.selecao.banca.banca_que_julga_o_recurso_nao_se_aplica")]
    [InlineData("dedicada", "criterioDeAtribuicaoDoRecurso", "SOMENTE_OUTRO_AVALIADOR", "uniplus.selecao.banca.criterio_de_atribuicao_do_recurso_nao_se_aplica")]
    [InlineData("avaliadora", "criterioDeAtribuicaoDoRecurso", "SOMENTE_OUTRO_AVALIADOR", "uniplus.selecao.banca.criterio_de_atribuicao_do_recurso_nao_se_aplica")]
    [InlineData("avaliadora", "presidenciaPodeRedesignarRecurso", "true", "uniplus.selecao.banca.redesignacao_de_recurso_nao_se_aplica")]
    [InlineData("duas", "criterioDeAtribuicaoDoRecurso", "QUEM_AVALIOU", "uniplus.selecao.banca.quem_avaliou_com_outra_banca")]
    [InlineData("duas", "bancaQueJulgaORecurso", "PROPRIA_BANCA", "uniplus.selecao.banca.banca_que_julga_o_recurso_divergente")]
    [InlineData("duas", "criterioDeAtribuicaoDoRecurso", "SEM_PREFERENCIA", "uniplus.selecao.banca.criterios_de_atribuicao_do_recurso_diferentes")]
    [InlineData("referencia", "tipoDeAtoDeReferenciaDaAnalise", "ATO_CONGELANTE_DE_TESTE", "uniplus.selecao.processo_seletivo.tipo_de_referencia_congelante_diferente")]
    public async Task Retificar_DeclaracaoIncompativel_RecusaComCodigo(string cenario, string campo, string valor, string codigo)
    {
        await TiposDeAtoSeeder.SemearTipoAsync(fixture.Factory.Services, "ATO_CONGELANTE_DE_TESTE", unicoPorObjeto: false);
        (HttpClient cliente, Guid processo) = await PublicarAsync(false, cenario == "duas" ? DuasBancasSemDedicada : null);
        using (cliente)
        {
            (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            JsonObject destino = DestinoDaDeclaracao(configuracao, cenario);
            destino[campo] = valor == "true" ? JsonValue.Create(true) : JsonValue.Create(valor);
            Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
            using HttpResponseMessage resposta = await RetificacaoDeProcessoPublicadoDeTeste.EnviarComAConfiguracaoAsync(cliente, processo, documento, configuracao);
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
            JsonNode.Parse(corpo)!["errors"]!.AsArray().Select(erro => erro!["code"]!.GetValue<string>()).Should().Contain(codigo);
        }
    }

    private static JsonObject DestinoDaDeclaracao(JsonObject configuracao, string cenario) =>
        cenario == "referencia" ? configuracao["identificacao"]!.AsObject() :
        cenario == "dedicada" ? BancaDedicada(configuracao) :
        cenario == "avaliadora" ? Banca(configuracao) : Bancas(configuracao)[0]!.AsObject();

    private async Task<(HttpClient, Guid)> PublicarAsync(bool declarar, Action<ProcessoSeletivo>? complementar = null, bool escolherMotivoDaAnalise = false)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OpcoesDoProcessoSeletivoPublicavel opcoes = OpcoesDaPublicacao(declarar, complementar);
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(banco, opcoes);
        if (escolherMotivoDaAnalise) await EscolherMotivoDaAnaliseAsync(banco, processo);
        HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(cliente, processo.Id, documento.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        return (cliente, processo.Id);
    }

    private static OpcoesDoProcessoSeletivoPublicavel OpcoesDaPublicacao(bool declarar, Action<ProcessoSeletivo>? complementar) =>
        new()
        {
            Nome = $"Processo de teste {Guid.CreateVersion7()}",
            InicioDaFaseDeResultado = DateTimeOffset.UtcNow.AddDays(30),
            FimDasInscricoes = DateTimeOffset.UtcNow.AddDays(35),
            ComCicloDeRecurso = true,
            Complementar = configuracao => { Declarar(configuracao, declarar); complementar?.Invoke(configuracao); },
        };

    private async Task EscolherMotivoDaAnaliseAsync(UniPlusDbContext banco, ProcessoSeletivo processo)
    {
        Guid motivoId = await MotivoDoCadastroDeTeste.SemearIdAsync(fixture.Factory.Services);
        MotivoDeDecisao origem = (await banco.MotivosDeDecisao.FindAsync(motivoId))!;
        LugarDaDecisao lugar = LugarDaDecisao.DaEtapa(processo.Etapas.Single().Id);
        MotivoDeDecisaoDoProcesso escolha = EscolhaDosMotivos.Incluir(new(processo, lugar, [], origem)).Value!;
        banco.MotivosDeDecisaoDoProcesso.Add(escolha);
        await banco.SaveChangesAsync();
    }

    private static void BancaDedicadaSemVotacao(ProcessoSeletivo processo)
    {
        FaseCronograma fase = processo.CronogramaFases.Single();
        BancaRequerida original = fase.BancasRequeridas.Single(banca => banca.Tipo.JulgaRecurso);
        BancaRequerida avaliadora = fase.BancasRequeridas.Single(banca => banca.Tipo.AvaliaOMerito);
        RegraDeDeliberacao regra = RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!;
        BancaRequerida dedicada = BancaRequerida.Criar(original.Chave, original.Tipo, [.. original.CandidatosAtendidos], regra);
        dedicada.DeclararDistribuicaoDosCadastros(null, "MANUAL", "banca").IsSuccess.Should().BeTrue();
        processo.DefinirCronogramaFases([FaseComBancas(fase, dedicada, avaliadora)], [], new([])).IsSuccess.Should().BeTrue();
    }

    private static void DuasBancasSemDedicada(ProcessoSeletivo processo)
    {
        FaseCronograma fase = processo.CronogramaFases.Single();
        BancaRequerida original = fase.BancasRequeridas.First(banca => banca.Tipo.AvaliaOMerito);
        BancaRequerida primeira = BancaRequerida.Criar(original.Chave, CopiarTipo(), CopiarCandidatos(), BancasDeTeste.Regra());
        BancaRequerida segunda = BancaRequerida.Criar(ChaveLocal.Criar("segunda_banca").Value!, CopiarTipo(), CopiarCandidatos(), BancasDeTeste.Regra());
        DeclararImpedimentoNasBancas(primeira, segunda);
        FaseCronograma atualizada = FaseComBancas(fase, primeira, segunda);
        processo.DefinirCronogramaFases([atualizada], [], new([])).IsSuccess.Should().BeTrue();
        PublicoDasEtapasDeTeste.DeclararBancas(processo);

        TipoDeBancaCopiado CopiarTipo() => new(original.Tipo.OrigemId, original.Tipo.Codigo, original.Tipo.Nome, original.Tipo.Papel,
            original.Tipo.ExigeDuasOuMaisBancas, original.Tipo.EncerraRecursoNaPrimeiraInstancia, original.Tipo.TiposDeDecisaoJulgados);
        CategoriaJulgada[] CopiarCandidatos() => [.. original.CandidatosAtendidos.Select(c => CategoriaJulgada.Criar(c.CategoriaDocumentoOrigemId, c.Codigo, c.Nome))];
    }

    private static void DeclararImpedimentoNasBancas(BancaRequerida primeira, BancaRequerida segunda)
    {
        foreach (BancaRequerida banca in new[] { primeira, segunda })
        {
            banca.DeclararImpedimentoDeQuemAvaliou(true);
            banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
        }
    }

    private static FaseCronograma FaseComBancas(FaseCronograma fase, BancaRequerida primeira, BancaRequerida segunda)
    {
        OrigemDoTipoDeFase origem = new(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao, fase.OrganizadaEmChamadas) { Nome = fase.TipoFaseNome };
        PublicacoesDaFase publicacoes = new([.. fase.Produtos], fase.RegraRecurso, [.. fase.TiposDeDecisao.Select(tipo => tipo.Codigo())], fase.RegraDeHomologacao);
        return FaseCronograma.Criar(fase.Chave, origem, new(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel), publicacoes, [primeira, segunda]).Value!;
    }

    private async Task RetificarJulgamentoAsync(HttpClient cliente, Guid processo, string? julgamento, string numero)
    {
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        if (julgamento is null) BancaDaEtapa(configuracao).Remove("bancaQueJulgaORecurso");
        else BancaDaEtapa(configuracao)["bancaQueJulgaORecurso"] = julgamento;
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(documento);
        corpo["numero"] = numero;
        corpo["configuracao"] = configuracao;
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        ((string?)BancaDaEtapa(atual)["bancaQueJulgaORecurso"]).Should().Be(julgamento);
    }

    private static JsonArray Bancas(JsonObject documento) => documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray();

    private static JsonObject BancaDaEtapa(JsonObject documento) => documento["etapas"]![0]!["bancas"]![0]!.AsObject();

    private static void DeclararBancaDaEtapa(ProcessoSeletivo processo, BancaQueJulgaORecurso julgamento)
    {
        EtapaProcesso etapa = processo.Etapas.Single();
        BancaDaEtapa banca = BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental);
        banca.DeclararBancaQueJulgaORecurso(julgamento);
        etapa.DefinirBancas([banca]);
        etapa.DefinirTiposDeDecisao([TipoMotivoDeDecisao.AnaliseDocumental.Codigo()]).IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
    }

    private static void ConferirDuasBancas(JsonObject documento, string julgamento)
    {
        JsonArray bancas = Bancas(documento);
        bancas.Should().HaveCount(2);
        foreach (JsonNode? banca in bancas)
        {
            ((string?)banca!["bancaQueJulgaORecurso"]).Should().Be(julgamento);
            ((bool?)banca["impedeQuemAvaliouDeJulgarORecurso"]).Should().BeTrue();
        }
    }

    private static void Declarar(ProcessoSeletivo processo, bool declarar)
    {
        if (!declarar) return;
        BancaRequerida dedicada = processo.CronogramaFases.Single().BancasRequeridas.Single(banca => banca.Tipo.JulgaRecurso);
        BancaRequerida avaliadora = processo.CronogramaFases.Single().BancasRequeridas.Single(banca => banca.Tipo.AvaliaOMerito);
        dedicada.DeclararDistribuicaoDosCadastros(null, null, "banca", "SEM_PREFERENCIA").IsSuccess.Should().BeTrue();
        dedicada.DeclararRedesignacao(null, false);
        avaliadora.DeclararImpedimentoDeQuemAvaliou(false);
        avaliadora.DeclararRedesignacao(false, null);
    }

    private async Task RetificarAsync(HttpClient cliente, Guid processo, bool? valor, string? criterio, string numero)
    {
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject banca = BancaDedicada(configuracao);
        if (criterio is null) banca.Remove("criterioDeAtribuicaoDoRecurso");
        else banca["criterioDeAtribuicaoDoRecurso"] = criterio;
        DefinirBooleanos(banca, valor, ["presidenciaPodeRedesignarRecurso"]);
        DefinirBooleanos(Banca(configuracao), valor, ["impedeQuemAvaliouDeJulgarORecurso", "presidenciaPodeRedesignarAnalise"]);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(documento);
        corpo["numero"] = numero;
        corpo["configuracao"] = configuracao;
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        Conferir(atual, valor, criterio);
    }

    private static JsonObject Banca(JsonObject documento) => documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray()[^1]!.AsObject();

    private static JsonObject BancaDedicada(JsonObject documento) => Bancas(documento)[0]!.AsObject();

    private static void DefinirBooleanos(JsonObject banca, bool? valor, string[] campos)
    {
        foreach (string campo in campos)
        {
            if (valor is null) banca.Remove(campo);
            else banca[campo] = valor.Value;
        }
    }

    private static void Conferir(JsonObject documento, bool? valor, string? criterio)
    {
        ((string?)BancaDedicada(documento)["criterioDeAtribuicaoDoRecurso"]).Should().Be(criterio);
        ((bool?)Banca(documento)["impedeQuemAvaliouDeJulgarORecurso"]).Should().Be(valor);
        ((bool?)Banca(documento)["presidenciaPodeRedesignarAnalise"]).Should().Be(valor);
        ((bool?)BancaDedicada(documento)["presidenciaPodeRedesignarRecurso"]).Should().Be(valor);
        Banca(documento)["bancaQueJulgaORecurso"].Should().BeNull();
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class BancasAcrescentadasNaRetificacaoTests
{
    private const string Base = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z","bancasRequeridas":[]}]},"etapas":[{"chave":"etapa","faseChave":"fase","bancas":[]}]}""";
    private const string Votacao = """{"modo":"COLEGIADA_COM_VOTACAO","integrantes":3,"suplentes":1,"quorum":2,"criterio":"MAIORIA_ABSOLUTA","desempate":"VOTO_DA_PRESIDENCIA","encerramento":"PRESIDENCIA_NO_QUORUM"}""";

    [Fact]
    public async Task Retificar_DuasBancasBiopsicossociaisJulgamRecurso_AceitaSemBancaDeRecurso()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        ConfigurarTipos(cenario);
        JsonObject enviado = Documento();
        JsonArray bancas = enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray();
        bancas.Add(BancaBiopsicossocial("bio1"));
        bancas.Add(BancaBiopsicossocial("bio2"));
        (Result resposta, _) = await RetificarAsync(cenario, enviado);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        cenario.EntradaCanonicalizada!.Processo.CronogramaFases.Single().BancasRequeridas
            .Count(b => b.Tipo.Codigo == TipoDeBanca.AvaliacaoBiopsicossocial).Should().Be(2);
    }

    private static JsonObject BancaBiopsicossocial(string chave)
    {
        JsonObject banca = Banca(chave, "BANCA_BIOPSICOSSOCIAL");
        banca["impedeQuemAvaliouDeJulgarORecurso"] = true;
        banca["bancaQueJulgaORecurso"] = "OUTRA_BANCA_DA_ANALISE";
        return banca;
    }

    [Fact]
    public async Task Retificar_TipoQueExigeDuasBancasComUmaSo_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        cenario.Servicos.CadastrosDaRetificacao.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [Tipo(TipoDeBanca.Heteroidentificacao) with { ExigeDuasOuMaisBancas = true }]);
        JsonObject enviado = Documento();
        JsonObject banca = Banca("hetero", "BANCA_HETEROIDENTIFICACAO");
        banca["modalidadesDaConvocacao"] = new JsonArray("LB_PPI");
        enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Add(banca);
        CadastrosDasVagasDoRascunhoDeTeste.CadastrarModalidades(cenario.Servicos.CadastrosDaRetificacao, [CadastrosVivos.Modalidade("LB_PPI")]);
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado);
        resposta.Errors.Should().Contain(e => e.Error.Code == "Banca.TipoExigeMaisDeUmaBanca" && e.Field == "/cronograma/fases/0/bancasRequeridas/0");
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public void Esquema_FaixaDeIntegrantesNaBanca_RecusaCampoNaoPrevisto()
    {
        JsonObject documento = JsonNode.Parse("""{"formato":"uniplus.selecao.configuracao","versaoFormato":1,"cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"INSCRICAO","bancasRequeridas":[{"chave":"banca","tipoBancaCodigo":"TIPO","faixaDeIntegrantes":{"minimo":1,"maximo":100}}]}]}}""")!.AsObject();
        EsquemaDoDocumentoDaConfiguracao esquema = new();
        esquema.Avaliar(documento).Should().Contain(e => e.Field == "/cronograma/fases/0/bancasRequeridas/0/faixaDeIntegrantes");
        documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]![0]!.AsObject().Remove("faixaDeIntegrantes");
        esquema.Avaliar(documento).Should().BeEmpty();
    }

    [Fact]
    public async Task Retificar_BancaDaFaseDoMesmoTipo_MantemExistenteEAcrescentaNaPosicaoSeguinte()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        BancaRequerida existente = cenario.Processo.CronogramaFases.Single().BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.Entrevista);
        (Guid id, int posicao) = (existente.Id, existente.PosicaoNoTipo);
        JsonObject enviado = Documento();
        enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Add(Banca("nova", "BANCA_ENTREVISTA"));
        (Result resposta, _) = await RetificarAsync(cenario, enviado);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        BancaRequerida[] bancas = [.. cenario.EntradaCanonicalizada!.Processo.CronogramaFases.Single().BancasRequeridas.Where(b => b.Tipo.Codigo == TipoDeBanca.Entrevista)];
        bancas.Select(b => (b.Id, b.PosicaoNoTipo)).Should().Contain((id, posicao));
        bancas.Single(b => b.Chave.Valor == "nova").PosicaoNoTipo.Should().Be(posicao + 1);
    }

    [Fact]
    public async Task Retificar_BancaDaEtapaDoMesmoTipo_MantemExistenteEAcrescentaNaPosicaoSeguinte()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        BancaDaEtapa existente = cenario.Processo.Etapas.Single().Bancas.Single();
        (Guid id, int posicao) = (existente.Id, existente.PosicaoNoTipo);
        JsonObject enviado = Documento();
        enviado["etapas"]![0]!["bancas"]!.AsArray().Add(Banca("nova", "BANCA_ENTREVISTA"));
        (Result resposta, _) = await RetificarAsync(cenario, enviado);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        BancaDaEtapa[] bancas = [.. cenario.EntradaCanonicalizada!.Processo.Etapas.Single().Bancas];
        bancas.Select(b => (b.Id, b.PosicaoNoTipo)).Should().Contain((id, posicao));
        bancas.Single(b => b.Chave.Valor == "nova").PosicaoNoTipo.Should().Be(posicao + 1);
    }

    [Fact]
    public async Task Retificar_BancaDaEtapaComMenosIntegrantesQueCorretores_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComCorretores();
        JsonObject enviado = Documento();
        JsonObject banca = Banca("nova", "BANCA_ANALISE_RECURSOS");
        banca["regraDeDeliberacao"]!["integrantes"] = 2;
        enviado["etapas"]![0]!["bancas"]!.AsArray().Add(banca);
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado);
        resposta.Errors.Should().Contain(e => e.Error.Code == "Banca.IntegrantesAbaixoDoMinimo" && e.Field == "/etapas/0/bancas/0");
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_CincoBancasNovas_GravaNaPosicaoDeCadaTipo()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        ConfigurarTipos(cenario);
        JsonObject enviado = DocumentoComCincoBancas();
        (Result resposta, _) = await RetificarAsync(cenario, enviado);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        BancaRequerida[] incluidas = [.. cenario.EntradaCanonicalizada!.Processo.CronogramaFases.Single().BancasRequeridas.Where(b => b.Chave.Valor != "banca_homologacao_inscricoes")];
        incluidas.Select(b => (b.Chave.Valor, b.PosicaoNoTipo)).Should().BeEquivalentTo(new[] { ("recurso", 1), ("hetero1", 1), ("hetero2", 2), ("bio1", 1), ("bio2", 2) });
        incluidas.Should().OnlyContain(b => b.RegraDeDeliberacao != null && b.RegraDeDeliberacao.Integrantes == 3 && b.RegraDeDeliberacao.Quorum == 2);
        await cenario.Servicos.Repositorio.Received(1).AdicionarVersaoConfiguracaoAsync(Arg.Is<VersaoConfiguracao>(v => v.NumeroVersao == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retificar_BancaAcrescentada_ConservaIdentificadorEPosicaoDaExistente()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        ConfigurarTipos(cenario);
        BancaRequerida existente = cenario.Processo.CronogramaFases.Single().BancasRequeridas.Single();
        (Guid id, int posicao) = (existente.Id, existente.PosicaoNoTipo);
        JsonObject enviado = Documento();
        enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Add(Banca("nova", "BANCA_ENTREVISTA"));
        (Result resposta, _) = await RetificarAsync(cenario, enviado);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        BancaRequerida mantida = cenario.EntradaCanonicalizada!.Processo.CronogramaFases.Single().BancasRequeridas.Single(b => b.Id == id);
        (mantida.Id, mantida.PosicaoNoTipo).Should().Be((id, posicao));
    }

    [Fact]
    public async Task Retificar_BancasRecusadasEAlteracaoNaoAceita_AcumulaAsCausasSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        Guid[] antes = [.. cenario.Processo.CronogramaFases.Single().BancasRequeridas.Select(b => b.Id)];
        JsonObject enviado = DocumentoComBancasRecusadas();
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado);
        resposta.Errors[0].Error.Code.Should().Be("ProcessoSeletivo.ConformidadeInsuficiente");
        resposta.Errors.Select(e => e.Field).Should().Equal(
            "/etapas", "/cronograma/fases/0/bancasRequeridas/0/tipoBancaCodigo",
            "/cronograma/fases/0/bancasRequeridas/0/categoriasDocumentoCodigos/0",
            "/cronograma/fases/0/bancasRequeridas/0/regraDeDeliberacao/suplentes", "/etapas/0/bancas/0/tipoBancaCodigo",
            "/etapas/0/bancas/0/regraDeDeliberacao/suplentes", "/classificacao");
        eventos.Should().BeEmpty();
        cenario.Processo.CronogramaFases.Single().BancasRequeridas.Select(b => b.Id).Should().Equal(antes);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static JsonObject DocumentoComBancasRecusadas()
    {
        JsonObject documento = Documento();
        documento["classificacao"] = new JsonObject { ["regra"] = "outra" };
        documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Add(BancaInvalida("fase_nova"));
        documento["etapas"]![0]!["bancas"]!.AsArray().Add(BancaInvalida("etapa_nova"));
        return documento;
    }

    private static JsonObject DocumentoComCincoBancas()
    {
        JsonObject documento = Documento();
        JsonArray bancas = documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray();
        bancas.Add(Banca("recurso", "BANCA_ANALISE_RECURSOS"));
        bancas.Add(Banca("hetero1", "BANCA_HETEROIDENTIFICACAO"));
        bancas.Add(Banca("hetero2", "BANCA_HETEROIDENTIFICACAO"));
        bancas.Add(Banca("bio1", "BANCA_BIOPSICOSSOCIAL"));
        bancas.Add(Banca("bio2", "BANCA_BIOPSICOSSOCIAL"));
        return documento;
    }

    private static JsonObject BancaInvalida(string chave)
    {
        JsonObject banca = Banca(chave, "AUSENTE");
        banca["categoriasDocumentoCodigos"] = new JsonArray("AUSENTE");
        banca["regraDeDeliberacao"]!["suplentes"] = -1;
        return banca;
    }

    private static CenarioDeRetificacaoPublicada Cenario()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComCronogramaPublicado([.. cenario.Processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase)]);
        cenario.ComUnidadesVivas(cenario.Processo.CronogramaFases.Single().UnidadeResponsavel!,
            new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        return cenario;
    }

    private static CenarioDeRetificacaoPublicada CenarioComBancasExistentes()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        processo.Etapas.Single().DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista)]);
        processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(processo.Id, processo.UnidadeAdministradoraOrigemId, processo.Declaracao());
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
        cenario.ComCronogramaPublicado([.. processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase)]);
        cenario.ComUnidadesVivas(processo.CronogramaFases.Single().UnidadeResponsavel!, new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        ConfigurarTipos(cenario);
        return cenario;
    }

    private static CenarioDeRetificacaoPublicada CenarioComCorretores()
    {
        ProcessoSeletivo processo = ProcessoComCorrecaoIndependente.ComBancaDaEtapa(3);
        VersaoConfiguracao versao = processo.Publicar(ProcessoComCorrecaoIndependente.Pedido(processo, ProcessoComCorrecaoIndependente.ComOsNumerosDoSeed())).Value!;
        processo.DequeueDomainEvents();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao);
        cenario.ComCronogramaPublicado([.. processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase)]);
        cenario.ComUnidadesVivas(processo.CronogramaFases.Single().UnidadeResponsavel!, new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        cenario.Servicos.ComCalendario(CalendarioVigenteReaderDeTeste.ComVigente());
        ConfigurarTipos(cenario);
        return cenario;
    }

    private static void ConfigurarTipos(CenarioDeRetificacaoPublicada cenario) =>
        cenario.Servicos.CadastrosDaRetificacao.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
        [Tipo(TipoDeBanca.AnaliseDeRecursos, PapelDaBanca.JulgaAPrimeiraInstancia), Tipo(TipoDeBanca.Heteroidentificacao),
         Tipo(TipoDeBanca.AvaliacaoBiopsicossocial), Tipo(TipoDeBanca.Entrevista)]);

    private static TipoBancaView Tipo(TipoDeBanca tipo, PapelDaBanca papel = PapelDaBanca.AvaliaOMerito) =>
        new(Guid.CreateVersion7(), tipo, "Banca", null, null, papel, false, false,
            papel == PapelDaBanca.AvaliaOMerito ? [TipoMotivoDeDecisao.NotaDaEtapa] : []);

    private static JsonObject Documento() => JsonNode.Parse(Base)!.AsObject();

    private static JsonObject Banca(string chave, string tipo) => new()
    {
        ["chave"] = chave,
        ["tipoBancaCodigo"] = tipo,
        ["modalidadesDaConvocacao"] = new JsonArray("AC"),
        ["regraDeDeliberacao"] = JsonNode.Parse(Votacao),
    };

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(CenarioDeRetificacaoPublicada cenario, JsonObject enviado)
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(new EsquemaDoDocumentoDaConfiguracao().Forma);
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Inclusão de banca",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        return cenario.Servicos.RetificarAsync(comando, esquema, Documento());
    }
}

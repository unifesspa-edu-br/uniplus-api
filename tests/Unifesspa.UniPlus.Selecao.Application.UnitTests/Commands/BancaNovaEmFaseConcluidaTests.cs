namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class BancaNovaEmFaseConcluidaTests
{
    [Fact]
    public async Task Retificar_BancaDaFaseRecusadaNaLeitura_IdentificaFaseExistente()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario();
        JsonObject enviado = cenario.Documento.DeepClone().AsObject();
        JsonArray bancas = enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray();
        bancas.Insert(0, BancaSemTipo());
        bancas.Insert(1, BancaComOutraChave());
        Result resposta = await cenario.RetificarAsync(enviado);
        ConferirIdentificadorDoLugar(resposta, "/cronograma/fases/0/bancasRequeridas/0", "/cronograma/fases/0/bancasRequeridas/1", "fases", "bancasRequeridas");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_BancaDaEtapaRecusadaNaLeitura_IdentificaEtapaExistente()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario();
        JsonObject enviado = cenario.Documento.DeepClone().AsObject();
        JsonArray bancas = (enviado["etapas"]![0]!["bancas"] ??= new JsonArray()).AsArray();
        bancas.Insert(0, BancaSemTipo());
        bancas.Insert(1, BancaComOutraChave());
        Result resposta = await cenario.RetificarAsync(enviado);
        ConferirIdentificadorDoLugar(resposta, "/etapas/0/bancas/0", "/etapas/0/bancas/1", "etapas", "bancas");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_BancaDaFaseRecusadaEAlteracaoNaoAceita_AcumulaRecusasSemGravar()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario();
        JsonObject enviado = DocumentoComAlteracao(cenario);
        enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray().Insert(0, BancaSemTipo());
        Result resposta = await cenario.RetificarAsync(enviado);
        ConferirCausas(resposta, "/cronograma/fases/0/bancasRequeridas/0", "FaseCronograma.TipoBancaNaoEncontrado");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_BancaDaEtapaRecusadaEAlteracaoNaoAceita_AcumulaRecusasSemGravar()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario();
        JsonObject enviado = DocumentoComAlteracao(cenario);
        (enviado["etapas"]![0]!["bancas"] ??= new JsonArray()).AsArray().Insert(0, BancaSemTipo());
        Result resposta = await cenario.RetificarAsync(enviado);
        resposta.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("/etapas", "ProcessoSeletivo.ConformidadeInsuficiente"),
            ("/etapas/0/bancas/0/tipoBancaCodigo", "EtapaProcesso.TipoBancaNaoEncontradoOuInativo"),
            ("/etapas/0/condicaoDoPublico/0/0/codigoDoDado", "DocumentoExigido.DadoDeFormularioNaoAlcancado"),
            ("/etapas/0/bancas/0", RetificacaoErrorCodes.BancaNovaEmFaseConcluida),
            ("/classificacao/casasArredondamento", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_BancaNovaNaFaseConcluida_RecusaSemGravar()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario();
        JsonObject enviado = cenario.Documento.DeepClone().AsObject();
        JsonArray bancas = enviado["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray();
        bancas.Insert(0, Banca());
        Result resposta = await cenario.RetificarAsync(enviado);
        ConferirRecusa(resposta, "/cronograma/fases/0/bancasRequeridas/0", cenario);
        resposta.Errors.Single(e => e.Error.Code == RetificacaoErrorCodes.BancaNovaEmFaseConcluida)
            .Identificadores!.Select(i => i.Lista).Should().Equal("fases", "bancasRequeridas");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_BancaNovaNaEtapaDeFaseConcluida_RecusaSemGravar()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario();
        JsonObject enviado = cenario.Documento.DeepClone().AsObject();
        (enviado["etapas"]![0]!["bancas"] ??= new JsonArray()).AsArray().Insert(0, Banca());
        Result resposta = await cenario.RetificarAsync(enviado);
        ConferirRecusa(resposta, "/etapas/0/bancas/0", cenario);
        resposta.Errors.Single(e => e.Error.Code == RetificacaoErrorCodes.BancaNovaEmFaseConcluida)
            .Identificadores!.Select(i => i.Lista).Should().Equal("etapas", "bancas");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static CenarioDasExigenciasNaRetificacao Cenario()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(preparar: PrepararOfertaFederal);
        cenario.ConcluirFase();
        ConfigurarDados(cenario);
        cenario.Servicos.Modalidades.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(
            [CadastrosVivos.Modalidade("AC"), .. ModalidadesFederaisLei12711.Codigos.Select(CadastrosVivos.Modalidade)]);
        cenario.Servicos.ComRegrasDeConsolidacao(RegrasDeConsolidacaoDeTeste.Catalogo([.. RegrasDoCatalogoDeTeste.Todas, RegraFederal(TipoRegra.RegraOcupacaoVagas), RegraFederal(TipoRegra.RegraQuadroRemanejamento), RegraPorCodigo(RegraDeDistribuicaoDeVagas.Lei12711.Codigo()), RegraPorCodigo(RegraDeAjusteDaDistribuicaoDeVagas.AjusteDoTotalPeloArtigo11.Codigo())]));
        cenario.Servicos.Codecs.Reidratar(Arg.Any<VersaoConfiguracao>())
            .Returns(chamada => LerVersao(chamada.Arg<VersaoConfiguracao>()));
        cenario.Servicos.CadastrosDaRetificacao.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoBancaView(Guid.CreateVersion7(), TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.NotaDaEtapa])]);
        return cenario;
    }

    private static void ConfigurarDados(CenarioDasExigenciasNaRetificacao cenario)
    {
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Com(CadastrosVivos.DadosDeModalidade());
        DadoCandidatoView modelo = dados.Single(dado => dado.Codigo == "DESEJA_NOME_SOCIAL");
        DadoCandidatoView[] catalogo = [.. dados, .. OpcaoPelasCotasDaLei.DependenciasDaOpcao.Append(OpcaoPelasCotasDaLei.Dado).Select(codigo => modelo with { Codigo = codigo })];
        cenario.Servicos.CadastrosDaRetificacao.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(catalogo);
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();
        reader.ListarAsync(Arg.Any<CancellationToken>()).Returns(catalogo);
        cenario.Servicos.ComCatalogoDeDados(reader);
    }

    private static void PrepararOfertaFederal(ProcessoSeletivo processo)
    {
        RegraCatalogo ocupacao = RegraFederal(TipoRegra.RegraOcupacaoVagas);
        RegraCatalogo quadro = RegraFederal(TipoRegra.RegraQuadroRemanejamento);
        JsonElement[] itens = [.. quadro.DeclaracaoDaRegra.GetProperty("quadro_de_remanejamento").EnumerateArray()];
        string?[] ordem = [.. itens.Select(item => item.GetProperty("modalidade").GetString())];
        LinhaDeclarada[] linhas = [.. itens.Select(item => new LinhaDeclarada(item.GetProperty("modalidade").GetString(),
            item.TryGetProperty("destinos", out JsonElement destinos) ? destinos.EnumerateArray().Select(destino => destino.GetString()).ToArray() : null))];
        ModalidadeSelecionada[] modalidades = ModalidadesFederais(ordem);
        ConfiguracaoDistribuicaoVagas oferta = CriarOfertaFederal(modalidades);
        processo.DefinirDistribuicaoVagas([oferta], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        processo.DefinirPreenchimentoDasVagas(new(new(RegraDoCatalogoCitada.De(ocupacao)), new(RegraDoCatalogoCitada.De(quadro)), null, ordem, linhas)).IsSuccess.Should().BeTrue();
        RegrasDeAplicabilidadeDeTeste.DerivarOQueAOpcaoPelasCotasCita(processo);
        AjustarBancaDaFase(processo, ordem);
    }

    private static ModalidadeSelecionada[] ModalidadesFederais(string?[] ordem)
    {
        return [.. ordem.Select(codigo => ModalidadeSelecionada.Criar(
            ModalidadesNoCadastroDeTeste.Da(codigo!, codigo == "AC" ? NaturezaLegalModalidade.Ampla : NaturezaLegalModalidade.CotaReservada,
                codigo == "AC" ? ComposicaoVagasModalidade.RestanteDasVagasOfertadas : ComposicaoVagasModalidade.DentroDaReservaLegal) with
            { RegraRemanejamento = codigo == "AC" ? null : RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento,
                AcaoQuandoIndeferido = codigo == "AC" ? null : "RETIRA_A_MODALIDADE", BaseLegal = "Lei 12.711/2012" }).Value!)];
    }

    private static void AjustarBancaDaFase(ProcessoSeletivo processo, string?[] ordem)
    {
        FaseCronograma fase = processo.CronogramaFases.Single();
        ModalidadeDaConvocacaoCopiada[] convocacao = [.. ordem.Select(codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo!, CadastrosVivos.IdentidadeDe(codigo!)))];
        ConferenciasDasBancasPorChave conferencias = new(fase.BancasRequeridas.Select(banca => new ConferenciaDaBancaDeclarada(banca.Chave, convocacao, [])));
        processo.DefinirCronogramaFases([fase], [], conferencias).IsSuccess.Should().BeTrue();
    }

    private static ConfiguracaoDistribuicaoVagas CriarOfertaFederal(ModalidadeSelecionada[] modalidades)
    {
        return ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(), new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 90,
            PercentualDaReservaLegal = 0.5m,
            ReferenciaDemografica = ReferenciaReservaDemograficaSnapshot.Criar(Guid.CreateVersion7(), "Censo IBGE 2022", 78.55m, 1.20m, 8.40m, "Lei 12.711/2012").Value!,
            RegraDeAjuste = RegraPorCodigo(RegraDeAjusteDaDistribuicaoDeVagas.AjusteDoTotalPeloArtigo11.Codigo()).Referencia(),
            RegraDeDistribuicao = RegraPorCodigo(RegraDeDistribuicaoDeVagas.Lei12711.Codigo()).Referencia(),
            Modalidades = modalidades,
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
    }

    private static RegraCatalogo RegraFederal(TipoRegra tipo)
    {
        RegraCatalogoSeedItem item = RegraCatalogoSeed.Itens.First(regra => regra.Tipo == tipo);
        return DaSemente(item);
    }

    private static RegraCatalogo RegraPorCodigo(string codigo) => DaSemente(RegraCatalogoSeed.Itens.First(item => item.Codigo == codigo));

    private static RegraCatalogo DaSemente(RegraCatalogoSeedItem item) => RegraCatalogo.Criar(item.Codigo, item.Versao, item.Tipo, JsonSerializer.Deserialize<JsonElement>(item.DeclaracaoDaRegraJson),
            JsonSerializer.Deserialize<JsonElement>(item.InvariantesJson), item.BaseLegal);

    private static Result<EnvelopeReidratado> LerVersao(VersaoConfiguracao versao)
    {
        DocumentoCongelado documento = new(versao.ConfiguracaoCongeladaCanonica, "0.0.65", versao.AlgoritmoHash, versao.AtoCriadorHash);
        VersaoConfiguracao copia = VersaoConfiguracao.Abrir(versao.ProcessoSeletivoId, documento, versao.AtoCriadorId,
            versao.AtorUsuarioContaId, versao.VigenteAPartirDe);
        return new EnvelopeCodec().Reidratar(copia);
    }

    private static JsonNode Banca() => JsonNode.Parse("""{"chave":"nova","tipoBancaCodigo":"BANCA_ENTREVISTA","modalidadesDaConvocacao":["AC"],"regraDeDeliberacao":{"modo":"COLEGIADA_COM_VOTACAO","integrantes":3,"suplentes":1,"quorum":2,"criterio":"MAIORIA_ABSOLUTA","desempate":"VOTO_DA_PRESIDENCIA","encerramento":"PRESIDENCIA_NO_QUORUM"}}""")!;

    private static JsonNode BancaComOutraChave()
    {
        JsonNode banca = Banca();
        banca["chave"] = "outra";
        return banca;
    }

    private static void ConferirIdentificadorDoLugar(Result resposta, string campoRecusado, string campoAceito, string lista, string listaDasBancas)
    {
        FieldError[] recusas = [.. resposta.Errors.Where(e => e.Error.Code == RetificacaoErrorCodes.BancaNovaEmFaseConcluida)];
        recusas.Should().HaveCount(2);
        FieldError recusada = recusas.Single(e => e.Field == campoRecusado);
        FieldError aceita = recusas.Single(e => e.Field == campoAceito);
        aceita.Identificadores!.Select(i => i.Lista).Should().Equal(lista, listaDasBancas);
        recusada.Identificadores.Should().Equal(aceita.Identificadores!.Take(1));
    }

    private static JsonObject DocumentoComAlteracao(CenarioDasExigenciasNaRetificacao cenario)
    {
        JsonObject documento = cenario.Documento.DeepClone().AsObject();
        documento["classificacao"]!["casasArredondamento"] = 4;
        return documento;
    }

    private static JsonNode BancaSemTipo()
    {
        JsonNode banca = Banca();
        banca["tipoBancaCodigo"] = "AUSENTE";
        return banca;
    }

    private static void ConferirCausas(Result resposta, string campo, string codigo) =>
        resposta.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ($"{campo}/tipoBancaCodigo", codigo),
            ("/etapas/0/condicaoDoPublico/0/0/codigoDoDado", "DocumentoExigido.DadoDeFormularioNaoAlcancado"),
            (campo, RetificacaoErrorCodes.BancaNovaEmFaseConcluida),
            ("/classificacao/casasArredondamento", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));

    private static void ConferirRecusa(Result resposta, string campo, CenarioDasExigenciasNaRetificacao cenario)
    {
        resposta.IsFailure.Should().BeTrue();
        CitacaoDaFase citacao = cenario.Processo.CronogramaFases.Single().Citacao;
        resposta.Errors.Should().Contain(e => e.Field == campo && e.Error.Code == RetificacaoErrorCodes.BancaNovaEmFaseConcluida
            && e.Error.Message == $"A fase {citacao} já foi concluída; uma banca nova nela não pode ser incluída na retificação.");
    }
}

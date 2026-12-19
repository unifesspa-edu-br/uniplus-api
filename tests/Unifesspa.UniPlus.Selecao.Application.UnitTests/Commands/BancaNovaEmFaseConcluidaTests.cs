namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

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
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        cenario.ConcluirFase();
        cenario.Servicos.Codecs.Reidratar(Arg.Any<VersaoConfiguracao>())
            .Returns(chamada => LerVersao(chamada.Arg<VersaoConfiguracao>()));
        cenario.Servicos.CadastrosDaRetificacao.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoBancaView(Guid.CreateVersion7(), TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.NotaDaEtapa])]);
        return cenario;
    }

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
